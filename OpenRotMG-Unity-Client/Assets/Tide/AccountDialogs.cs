using System;
using UnityEngine;
using Tide.Net;

namespace Tide {
    public sealed partial class Harbour {
        enum AccountView { SignIn, Register, Forgot, Change, Current }
        AccountView accountView;
        Page accountOrigin=Page.Online;
        readonly string[] loginFields={"","",""};
        bool agreed,verified,mailSent,keyboardOpen,resetSent,retryStatus;
        string keyboardEntry="",accountMessage="",accountWarning="";
        int messageRow;
        const int FormX=256,FieldX=279;

        void ClearAccountForm() {
            for(int i=0;i<loginFields.Length;i++) loginFields[i]="";
            agreed=keyboardOpen=resetSent=retryStatus=false;
            keyboardEntry=accountMessage="";
            field=messageRow=0;
        }
        void RememberAccountOrigin() {
            if(page==Page.LoginChoice||page==Page.Login) return;
            accountOrigin=page==Page.Title||page==Page.Roster||page==Page.Classes?page:Page.Online;
            mailSent=verified=false;
            accountWarning="";
        }
        void OpenAccount(AccountView view,string email="") {
            RememberAccountOrigin();
            ClearAccountForm();
            if(accountWarning==Account.TermsUrl)accountWarning="";
            accountView=view;
            if(view==AccountView.SignIn||view==AccountView.Register||view==AccountView.Forgot) {
                remember=false;loginFields[0]=email;
            }
            Go(Page.Login);
            if(view==AccountView.Current) selected=CurrentActions-1;
        }
        void StartRegistration() { OpenAccount(AccountView.Register); }
        void InspectAccount() {
            OpenAccount(AccountView.Current);
            RequestStatus();
        }
        void RequestStatus() {
            retryStatus=false;
            AccountRequest(Account.VerifyPath,Account.AccountForm(Account.VerifyPath,user,password,""));
        }
        void StatusUnavailable() {
            retryStatus=true;verified=mailSent=false;
            AccountProblem(0,"Status unavailable. Click to retry.");
        }
        int FieldCount { get {
            switch(accountView) {
                case AccountView.Current:return 0;
                case AccountView.Forgot:return 1;
                case AccountView.SignIn:return 2;
                default:return 3;
            }
        } }
        string AccountFieldName(int row) {
            if(accountView==AccountView.Change)
                return row==0?"Password":row==1?"New Password":"Retype New Password";
            return row==0?"Email":row==1?"Password":"Retype Password";
        }
        bool AccountSecret(int row) { return row!=0||accountView==AccountView.Change; }
        int AccountLimit(int row) { return AccountSecret(row)?128:245; }
        void EditAccountField(int row,string value) {
            loginFields[row]=value;
            accountMessage="";resetSent=false;
        }
        void CloseAccountKeyboard(bool accept) {
            if(accept) EditAccountField(field,keyboardEntry);
            keyboardOpen=false;keyboardEntry="";
            selected=field;
            if(accept) {
                selected=field+1;
                if(selected==FieldCount&&accountView!=AccountView.Register) selected=FormActions-1;
            }
            field=selected<FieldCount?selected:-1;
        }
        void AccountProblem(int row,string message) {
            messageRow=row;accountMessage=message;
            if(accountView!=AccountView.Current) {
                selected=row;field=row<FieldCount?row:-1;
            }
        }
        void SubmitAccount() {
            if(request!=null||review||localGame) return;
            accountMessage="";
            bool change=accountView==AccountView.Change;
            if(!change) loginFields[0]=loginFields[0].Trim();
            string first=loginFields[0],second=loginFields[1],repeat=loginFields[2];
            for(int i=0;i<Math.Min(FieldCount,2);i++) {
                string errorText=AccountSecret(i)?Account.PasswordError(loginFields[i]):Account.EmailError(loginFields[i]);
                if(errorText!="") {
                    AccountProblem(i,change&&i==0?"Incorrect password":i==0&&!change?"Not a valid email address":errorText);return;
                }
            }
            if(FieldCount==3&&second!=repeat) {AccountProblem(2,"Password does not match");return;}
            switch(accountView) {
                case AccountView.Register:
                    string reason=Account.RegistrationError(first,second,repeat,agreed);
                    if(reason!="") {AccountProblem(3,reason);return;}
                    AccountRequest(Account.RegisterPath,Account.RegistrationForm(GuestId(),first,second));
                    break;
                case AccountView.SignIn:
                    AccountRequest(Account.VerifyPath,Account.AccountForm(Account.VerifyPath,first,second,""));
                    break;
                case AccountView.Change:
                    AccountRequest(Account.ChangePath,Account.AccountForm(Account.ChangePath,user,first,second));
                    break;
                case AccountView.Forgot:
                    resetSent=false;
                    AccountRequest(Account.ForgotPath,Account.AccountForm(Account.ForgotPath,first,"",""));
                    break;
            }
        }
        // A sign-in for one session must never replace a different remembered account.
        bool SavedForThisAccount() {
            if(review||!profile.SavedLogin||user.Length==0) return false;
            string saved="",secret="";
            return profile.Login(false,ref saved,ref secret)&&String.Equals(saved,user,StringComparison.OrdinalIgnoreCase);
        }
        bool ForgetThisLogin() {
            return !SavedForThisAccount()||profile.Forget();
        }
        void SignedOut() {
            if(!ForgetThisLogin()) {accountWarning="Could not remove saved login.";return;}
            user=password="";account=null;accountOrigin=Page.Online;
            accountWarning="";verified=mailSent=false;
            OpenAccount(AccountView.SignIn);
        }
        void AccountTransportError() {
            if(request!=null) {
#if !UNITY_XBOX360 || UNITY_EDITOR
                request.Abort();
#endif
                request.Dispose();request=null;
            }
            string operation=accountAction;accountAction="";
            if(operation==Account.ChangePath) AccountProblem(0,"Change unconfirmed. Try signing in.");
            else if(operation==Account.RegisterPath) AccountProblem(0,"Registration unconfirmed. Try signing in.");
            else if(operation==Account.EmailPath) AccountProblem(0,"Could not send email. Click to retry.");
            else if(accountView==AccountView.Current) StatusUnavailable();
            else AccountProblem(0,"Could not connect. Please try again.");
        }
        void AccountResponse(string operation,string body) {
            accountMessage="";
            if(operation==Account.RegisterPath) {
                string problem=Account.RegistrationReply(body);
                if(problem==""||Account.GuestConverted(body)) {
                    if(!review) {profile.Guest="";profile.Save();}
                    accountOrigin=Page.Online;account=null;
                }
                if(problem!="") {AccountProblem(0,problem);return;}
                user=loginFields[0];password=loginFields[1];mailSent=verified=false;
                InspectAccount();return;
            }
            if(operation==Account.VerifyPath) {
                bool checkedEmail;
                if(!Account.TryVerify(body,out checkedEmail)) {
                    if(accountView==AccountView.Current) {
                        if(body!=null&&(body.IndexOf("invalid email or password",StringComparison.OrdinalIgnoreCase)>=0||
                            body.IndexOf("invalid credentials",StringComparison.OrdinalIgnoreCase)>=0)) {
                            OpenAccount(AccountView.SignIn,user);accountOrigin=Page.Online;
                            user=password="";account=null;AccountProblem(1,"Sign in again.");
                        } else StatusUnavailable();
                    } else AccountProblem(1,"Check your email and password.");
                    return;
                }
                verified=checkedEmail;
                if(accountView==AccountView.SignIn) {
                    user=loginFields[0];password=loginFields[1];mailSent=false;
                    accountOrigin=Page.Online;account=null;
                }
                OpenAccount(AccountView.Current);return;
            }
            bool success=Account.Succeeded(body);
            if(operation==Account.EmailPath) {
                if(success) {mailSent=true;selected=CurrentActions-1;}
                else AccountProblem(0,"Could not send email. Click to retry.");
                return;
            }
            if(operation==Account.ForgotPath) {
                resetSent=success;
                AccountProblem(0,success?"If registered, check email/spam.":"Request failed. Please try again.");
                return;
            }
            if(operation==Account.ChangePath) {
                if(!success) {
                    AccountProblem(0,body!=null&&body.Contains("busy")?"Account service busy. Try later.":"Incorrect password");return;
                }
                bool saved=SavedForThisAccount();
                password=loginFields[1];
                if(saved&&!profile.Login(true,ref user,ref password)) {
                    accountWarning=profile.Forget()?"Password changed. Sign in again next time.":"Password changed. Saved login is outdated.";
                }
                InspectAccount();
            }
        }

        int CurrentActions { get { return verified||mailSent?3:4; } }
        int FormActions { get {
            return FieldCount+2+(accountView==AccountView.Register?3:
                accountView==AccountView.SignIn?2:accountView==AccountView.Forgot?1:0);
        } }
        void AccountDialog() {
            if(keyboardOpen) {
                if(controls.Pad) {Keyboard();return;}
                CloseAccountKeyboard(true);
            }
            bool legacy=c.Legacy;
            c.Legacy=false;
            bool current=accountView==AccountView.Current;
            int count=current?CurrentActions:FormActions;
            if(Ready&&request==null) {
                bool shift=Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift);
                int move=controls.Pad?(controls.Step!=0?controls.Step:controls.Side):
                    Input.GetKeyDown(KeyCode.Tab)?(shift?-1:1):Input.GetKeyDown(KeyCode.UpArrow)?-1:Input.GetKeyDown(KeyCode.DownArrow)?1:0;
                if(move!=0) {
                    keyboardFocus=true;
                    selected=(selected+move+count)%count;
                    field=selected<FieldCount?selected:-1;
                }
            }
            c.RectAt(0,0,800,600,0,204);
            int h=current?(verified?228:248):100+88*FieldCount+(FormActions-FieldCount-2)*20+(accountView==AccountView.Register?4:0);
            int top=300-h/2;
            string title=current?"Current account":accountView==AccountView.Register?"Register in order to save your progress":
                accountView==AccountView.Forgot?"Forgot password? Request a reset link.":
                accountView==AccountView.Change?"Change your password":"Sign in";
            c.Bevel(FormX-1,top-1,290,h+2,0xffffff,5);
            c.Bevel(FormX,top,288,h,Slate,4);
            c.Bevel(FormX,top,288,32,0x4d4d4d,4);
            c.RectAt(FormX,top+26,288,6,0x4d4d4d);
            c.Label(title,FormX+13,top+9,12,Silver,false,false,264,false);
            if(current) DrawCurrentAccount(top,h);
            else DrawAccountFields(top,h);
            if(controls.Pad) c.Label("D-pad   Select       A   Choose       B   Back",400,top+h+14,14,Silver,false,true);
            c.Legacy=legacy;
        }
        bool AccountLabel(int id,string label,float x,float y,int size=12,bool bold=false,int color=0xffffff,float limit=245) {
            bool hover=Hover(x-3,y-3,Mathf.Min(limit,c.Measure(label,size,bold))+7,size+7);
            bool enabled=Ready&&request==null;
            bool highlight=enabled&&(hover||selected==id&&(controls.Pad||keyboardFocus));
            c.Label(label,x,y,size,highlight?Amber:request!=null?Silver:color,bold,false,limit);
            return enabled&&(hover&&controls.Click||selected==id&&controls.Ok);
        }
        bool AccountFooter(int id,string label,int bottom,bool cancel=false) {
            float width=c.Measure(label,18);
            return AccountLabel(id,label,cancel?400-width*.5f:FormX+266-width,bottom-41,18,true);
        }
        void ChooseField(int row) {
            selected=field=row;
            if(controls.Pad) {
                keyboardOpen=true;keyboardEntry=loginFields[field];selected=0;symbols=uppercase=false;
            }
#if UNITY_ANDROID && !UNITY_EDITOR
            else TextInput(loginFields[field]);
#endif
        }
        void DrawAccountFields(int top,int height) {
            int count=FieldCount;
            bool enabled=Ready&&request==null;
            if(enabled&&!controls.Pad&&field>=0&&field<count) {
                string text=TypeInto(loginFields[field],AccountLimit(field));
                if(text!=loginFields[field]) EditAccountField(field,text);
            }
            bool enter=false;
            for(int i=0;i<count;i++) {
                int y=top+51+88*i;
                bool hover=Hover(FieldX-2,y+22,242,36);
                bool active=field==i&&enabled;
                c.Label(AccountFieldName(i),FieldX+2,y,18,Silver);
                c.RectAt(FieldX-1,y+24,240,32,active&&controls.Pad?Amber:hover?0x777777:0x454545);
                c.RectAt(FieldX+1,y+26,236,28,0x333333);
                string text=AccountSecret(i)?new string('*',loginFields[i].Length):loginFields[i];
                string shown=Tail(text,20,224);
                c.Label(shown,FieldX+6,y+29,20,Silver,false,false,226,false);
                if(active&&!controls.Pad&&Time.unscaledTime%1<.56f)
                    c.RectAt(FieldX+6+c.Measure(shown,20,false),y+28,1,24,Silver);
                if(accountMessage!=""&&messageRow==i)
                    c.Label(accountMessage,FieldX,y+59,12,resetSent?Silver:0xfc8642,false,false,241);
                if(enabled&&controls.Click&&hover) { ChooseField(i);return; }
                if(enabled&&controls.Ok&&selected==i) {
                    if(controls.Pad) { ChooseField(i);return; }
                    if(i+1<count) {selected=field=i+1;return;}
                    enter=true;
                }
            }
            int action=count;
            int row=top+42+count*88;
            if(accountView==AccountView.Register) {
                bool check=Hover(FieldX-2,row-4,129,28);
                c.RectAt(FieldX+1,row-1,22,22,check||selected==action&&(controls.Pad||keyboardFocus)?Amber:0x454545);
                c.RectAt(FieldX+3,row+1,18,18,0x333333);
                if(agreed) {
                    for(int j=0;j<6;j++) c.RectAt(FieldX+5+j,row+9+j,3,3,Silver);
                    for(int j=0;j<9;j++) c.RectAt(FieldX+10+j,row+14-j,3,3,Silver);
                }
                const string prompt="I agree to the ";
                c.Label(prompt,FieldX+32,row+2,16,Silver);
                float linkX=FieldX+32+c.Measure(prompt,16);
                if(enabled&&(controls.Click&&check&&(!Hover(linkX-3,row-3,103,28))||controls.Ok&&selected==action)) {
                    agreed=!agreed;accountMessage="";selected=action;field=-1;
                }
                if(AccountLabel(++action,"Terms of Use",linkX,row+2,16,true,0x7070ff)) {
#if UNITY_XBOX360 && !UNITY_EDITOR
                    accountWarning=Account.TermsUrl;
#else
                    Application.OpenURL(Account.TermsUrl);
#endif
                    return;
                }
                c.Label(".",linkX+c.Measure("Terms of Use",16),row+2,16,Silver);
                if(messageRow==count&&accountMessage!="") c.Label(accountMessage,FieldX,row+22,12,0xfc8642,false);
                if(AccountLabel(++action,"Already Registered?  Click here to Sign In",FieldX+2,row+44)) {
                    OpenAccount(AccountView.SignIn,loginFields[0]);return;
                }
                action++;
            } else if(accountView!=AccountView.Change) {
                if(accountView==AccountView.SignIn) {
                    if(AccountLabel(action++,"Forgot your password?  Click here",FieldX+2,row)) {
                        OpenAccount(AccountView.Forgot,loginFields[0]);return;
                    }
                    row+=20;
                }
                if(AccountLabel(action++,"New user?  Click here to Register",FieldX+2,row)) {
                    OpenAccount(AccountView.Register,loginFields[0]);return;
                }
            }
            if(accountWarning!="") c.Label(accountWarning,400,top+height+34,15,Amber,false,true,600);
            if(AccountFooter(action++,"Cancel",top+height,true)||enabled&&Back) {
                if(accountView==AccountView.Change) InspectAccount();
                else if(accountView==AccountView.Forgot) OpenAccount(AccountView.SignIn,loginFields[0]);
                else {remember=false;Go(accountOrigin);}
                return;
            }
            string submit=accountView==AccountView.Register?"Register":accountView==AccountView.SignIn?"Sign in":"Submit";
            if(AccountFooter(action,request==null?submit:"Sending...",top+height)||enter) SubmitAccount();
        }
        void DrawCurrentAccount(int top,int height) {
            c.Label("Currently logged in as:",FieldX+2,top+51,18,Silver);
            c.Label(user,FieldX+2,top+81,16,Silver,false,false,238,false);
            int row=top+129;
            int action=0;
            if(!verified) {
                if(mailSent) c.Label("Email sent. Check inbox/spam.",FieldX+7,row,12,Silver,false);
                else {
                    string prompt=request!=null?(accountAction==Account.EmailPath?"Sending...":"Checking account..."):
                        accountMessage!=""?accountMessage:"Email not verified.  Click here to verify email.";
                    if(AccountLabel(action++,prompt,FieldX+2,row,12,false,accountMessage==""?0xffffff:0xfc8642)) {
                        accountMessage="";
                        if(retryStatus) RequestStatus();
                        else AccountRequest(Account.EmailPath,Account.AccountForm(Account.EmailPath,user,password,""));
                        return;
                    }
                }
                row+=20;
            }
            if(AccountLabel(action++,"Click here to change password",FieldX+2,row)) {
                OpenAccount(AccountView.Change);return;
            }
            if(AccountLabel(action++,"Not you?  Click here",FieldX+2,row+20)) {SignedOut();return;}
            if(accountWarning!="") c.Label(accountWarning,400,top+height+36,14,Amber,false,true,600);
            if(AccountFooter(action,"Continue",top+height)||Back&&request==null) {
                if(account!=null&&(accountOrigin==Page.Roster||accountOrigin==Page.Classes)) Go(accountOrigin);
                else if(!review) SignIn(false);
            }
        }
    }
}
