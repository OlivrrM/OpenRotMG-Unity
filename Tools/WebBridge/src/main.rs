//! Serves the Unity WebGL files alongside this executable and adapts the
//! browser's binary WebSocket to the same game service used by the native port.
use axum::{
    body::Bytes,
    extract::{
        ws::{Message, WebSocket, WebSocketUpgrade},
        DefaultBodyLimit, OriginalUri, Request, State,
    },
    http::{header, HeaderMap, StatusCode},
    middleware::{self, Next},
    response::{IntoResponse, Response},
    routing::{get, post},
    Router,
};
use futures_util::{SinkExt, StreamExt};
use std::{path::PathBuf, sync::Arc, time::Duration};
use tokio::{
    io::{AsyncReadExt, AsyncWriteExt},
    net::{TcpListener, TcpStream},
    sync::Semaphore,
    time::timeout,
};

const HOST: &str = "127.0.0.1:37851";
const ORIGIN: &str = "http://127.0.0.1:37851";
const GAME: &str = "game.openrotmg.org:2050";
const MAX_FRAME: usize = 1 << 20;
const MAX_RESPONSE: usize = 4 << 20;
const ROUTES: &[&str] = &[
    "/legacy-api/native-char/list",
    "/legacy-api/native-char/delete",
    "/legacy-api/native-char/fame",
    "/legacy-api/account/purchaseCharSlot",
    "/legacy-api/account/register",
    "/legacy-api/account/verify",
    "/legacy-api/account/sendVerifyEmail",
    "/legacy-api/account/changePassword",
    "/legacy-api/account/forgotPassword",
    "/legacy-api/guild/listMembers",
    "/legacy-api/guild/getBoard",
    "/legacy-api/guild/setBoard",
];
const FILES: &[(&str, &str)] = &[
    ("index.html", "text/html; charset=utf-8"),
    ("icon.png", "image/png"),
    ("online.js", "text/javascript"),
    ("jsencrypt.min.js", "text/javascript"),
    ("jsencrypt.LICENSE.txt", "text/plain"),
    ("Release/UnityLoader.js", "text/javascript"),
    ("Release/Web.memgz", "application/octet-stream"),
    ("Release/Web.datagz", "application/octet-stream"),
    ("Release/Web.jsgz", "application/octet-stream"),
];

#[derive(Clone)]
struct App {
    http: reqwest::Client,
    games: Arc<Semaphore>,
    posts: Arc<Semaphore>,
}

fn only(headers: &HeaderMap, name: &str, expected: &str) -> bool {
    let mut values = headers.get_all(name).iter();
    values.next().is_some_and(|h| h == expected) && values.next().is_none()
}

async fn local(req: Request, next: Next) -> Response {
    let headers = req.headers();
    let private = req.uri().path() == "/game" || req.method() == "POST";
    if !only(headers, "host", HOST)
        || (private && !only(headers, "origin", ORIGIN))
        || (headers.contains_key("origin") && !only(headers, "origin", ORIGIN))
    {
        return StatusCode::FORBIDDEN.into_response();
    }
    let mut response = next.run(req).await;
    let h = response.headers_mut();
    h.insert(header::X_FRAME_OPTIONS, "DENY".parse().unwrap());
    h.insert(header::CONTENT_SECURITY_POLICY, "frame-ancestors 'none'; base-uri 'none'; form-action 'none'; connect-src 'self' ws://127.0.0.1:37851 blob:".parse().unwrap());
    h.insert(header::X_CONTENT_TYPE_OPTIONS, "nosniff".parse().unwrap());
    h.insert(header::CACHE_CONTROL, "no-store".parse().unwrap());
    response
}

// Forward only the form, never cookies, headers, query strings or caller-selected URLs.
// The only upstream login endpoint is the official HTTPS service.
async fn account(
    State(app): State<App>,
    OriginalUri(uri): OriginalUri,
    headers: HeaderMap,
    form: Bytes,
) -> Result<Response, StatusCode> {
    let _permit = app
        .posts
        .try_acquire()
        .map_err(|_| StatusCode::TOO_MANY_REQUESTS)?;
    if !only(
        &headers,
        "content-type",
        "application/x-www-form-urlencoded",
    ) || uri.query().is_some()
        || !ROUTES.contains(&uri.path())
    {
        return Err(StatusCode::BAD_REQUEST);
    }
    let mut reply = app
        .http
        .post(format!("https://game.openrotmg.org{}", uri.path()))
        .header("content-type", "application/x-www-form-urlencoded")
        .body(form)
        .send()
        .await
        .map_err(|_| StatusCode::BAD_GATEWAY)?;
    if !reply.status().is_success() {
        return Err(StatusCode::BAD_GATEWAY);
    }
    let mut data = Vec::new();
    while let Some(chunk) = reply.chunk().await.map_err(|_| StatusCode::BAD_GATEWAY)? {
        if data.len() + chunk.len() > MAX_RESPONSE {
            return Err(StatusCode::BAD_GATEWAY);
        }
        data.extend_from_slice(&chunk);
    }
    Ok(([(header::CONTENT_TYPE, "application/octet-stream")], data).into_response())
}

async fn upgrade(State(app): State<App>, ws: WebSocketUpgrade) -> Result<Response, StatusCode> {
    let permit = app
        .games
        .try_acquire_owned()
        .map_err(|_| StatusCode::TOO_MANY_REQUESTS)?;
    Ok(ws
        .max_frame_size(MAX_FRAME)
        .max_message_size(MAX_FRAME)
        .on_upgrade(move |socket| async move {
            let _permit = permit;
            if let Ok(Ok(tcp)) = timeout(Duration::from_secs(10), TcpStream::connect(GAME)).await {
                let _ = tcp.set_nodelay(true);
                relay(socket, tcp).await;
            }
        }))
}

// Keep both read loops intact until one side exits. Cancelling a partial
// read_exact on every client input would desynchronize the native stream.
async fn relay(socket: WebSocket, tcp: TcpStream) {
    let (mut send, mut recv) = socket.split();
    let (mut input, mut output) = tcp.into_split();
    let upstream = async {
        while let Ok(Some(Ok(message))) = timeout(Duration::from_secs(45), recv.next()).await {
            match message {
                Message::Binary(bytes) if valid_frame(&bytes) => {
                    if !matches!(
                        timeout(Duration::from_secs(10), output.write_all(&bytes)).await,
                        Ok(Ok(()))
                    ) {
                        break;
                    }
                }
                Message::Ping(_) | Message::Pong(_) => continue,
                _ => break,
            }
        }
    };
    let downstream = async {
        loop {
            let Ok(Ok(size)) = timeout(Duration::from_secs(45), input.read_u32()).await else {
                break;
            };
            if !(5..=MAX_FRAME).contains(&(size as usize)) {
                break;
            }
            let mut packet = vec![0; size as usize];
            packet[..4].copy_from_slice(&size.to_be_bytes());
            if !matches!(
                timeout(Duration::from_secs(10), input.read_exact(&mut packet[4..])).await,
                Ok(Ok(_))
            ) {
                break;
            }
            if !matches!(
                timeout(
                    Duration::from_secs(10),
                    send.send(Message::Binary(packet.into()))
                )
                .await,
                Ok(Ok(()))
            ) {
                break;
            }
        }
    };
    tokio::select! { _ = downstream => (), _ = upstream => () }
}

fn valid_frame(data: &[u8]) -> bool {
    (5..=MAX_FRAME).contains(&data.len()) && data[..4] == (data.len() as u32).to_be_bytes()
}

fn router(root: PathBuf) -> Result<Router, Box<dyn std::error::Error>> {
    let state = App {
        http: reqwest::Client::builder()
            .https_only(true)
            .redirect(reqwest::redirect::Policy::none())
            .timeout(Duration::from_secs(20))
            .build()?,
        games: Arc::new(Semaphore::new(3)),
        posts: Arc::new(Semaphore::new(4)),
    };
    let mut app = Router::new().route("/game", get(upgrade));
    for path in ROUTES {
        app = app.route(path, post(account));
    }
    for &(name, kind) in FILES {
        let file = root.join(name);
        let data = Bytes::from(std::fs::read(&file).map_err(|e| {
            format!(
                "Extract the entire ZIP first. Cannot load {} ({e})",
                file.display()
            )
        })?);
        let path = if name == "index.html" {
            "/".to_owned()
        } else {
            format!("/{name}")
        };
        app = app.route(
            &path,
            get(move || async move { ([(header::CONTENT_TYPE, kind)], data) }),
        );
    }
    Ok(app
        .layer(DefaultBodyLimit::max(32768))
        .layer(middleware::from_fn(local))
        .with_state(state))
}

#[tokio::main(worker_threads = 2)]
async fn main() -> Result<(), Box<dyn std::error::Error>> {
    let root = std::env::current_exe()?.parent().unwrap().join("Web");
    let app = router(root)?;
    let listener = TcpListener::bind(HOST).await?;
    println!("OpenRotMG Unity  |  WebGL\n\nOpen {ORIGIN}/ in your browser.\nChoose Play, then Play as guest or Sign in.\nKeep this window open while playing. Press Ctrl+C to stop.");
    if !std::env::args().any(|a| a == "--no-open") {
        #[cfg(windows)]
        let _ = std::process::Command::new("explorer.exe")
            .arg(format!("{ORIGIN}/"))
            .spawn();
        #[cfg(target_os = "macos")]
        let _ = std::process::Command::new("open")
            .arg(format!("{ORIGIN}/"))
            .spawn();
        #[cfg(target_os = "linux")]
        let _ = std::process::Command::new("xdg-open")
            .arg(format!("{ORIGIN}/"))
            .spawn();
    }
    axum::serve(listener, app)
        .with_graceful_shutdown(async {
            let _ = tokio::signal::ctrl_c().await;
        })
        .await?;
    Ok(())
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn reject_incomplete_or_combined_frames() {
        assert!(valid_frame(&[0, 0, 0, 5, 17]));
        assert!(!valid_frame(&[0, 0, 0, 5]));
        assert!(!valid_frame(&[0, 0, 0, 5, 17, 0]));
        assert!(!valid_frame(&[0, 0, 0, 6, 17]));
    }
    #[test]
    fn origin_must_be_exact_and_unique() {
        let mut headers = HeaderMap::new();
        assert!(!only(&headers, "origin", ORIGIN));
        headers.insert("origin", "http://127.0.0.1:37851.example".parse().unwrap());
        assert!(!only(&headers, "origin", ORIGIN));
        headers.insert("origin", ORIGIN.parse().unwrap());
        assert!(only(&headers, "origin", ORIGIN));
        headers.append("origin", ORIGIN.parse().unwrap());
        assert!(!only(&headers, "origin", ORIGIN));
    }
}
