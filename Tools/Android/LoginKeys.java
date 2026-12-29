package org.openrotmg.unityclient;

import android.content.Context;
import android.os.Build;
import android.security.KeyPairGeneratorSpec;
import android.security.keystore.KeyGenParameterSpec;
import android.security.keystore.KeyProperties;
import java.math.BigInteger;
import java.security.KeyPairGenerator;
import java.security.KeyStore;
import java.security.SecureRandom;
import java.util.Arrays;
import java.util.Calendar;
import javax.crypto.Cipher;
import javax.crypto.KeyGenerator;
import javax.crypto.spec.GCMParameterSpec;
import javax.security.auth.x500.X500Principal;

// Only the random LoginEnvelope keys cross this bridge. Android keeps the
// wrapping key in its app-scoped Keystore. Split classes for older Dalvik VMs.
public final class LoginKeys {
    private static final String PROVIDER = "AndroidKeyStore";
    private static final String MODERN = "openrotmg.login.aes";
    private static final String OLD = "openrotmg.login.rsa";

    private static KeyStore keys() throws Exception {
        KeyStore store = KeyStore.getInstance(PROVIDER);
        store.load(null);
        return store;
    }

    public static boolean available() {
        if (Build.VERSION.SDK_INT < 18) return false;
        try { keys(); return true; } catch (Exception e) { return false; }
    }

    public static byte[] fresh() {
        byte[] key = new byte[64];
        new SecureRandom().nextBytes(key);
        return key;
    }

    public static byte[] wrap(Context context, byte[] key) throws Exception {
        if (key.length != 64 || Build.VERSION.SDK_INT < 18) return null;
        return Build.VERSION.SDK_INT >= 23 ? Modern.wrap(keys(), key) : Legacy.wrap(context, keys(), key);
    }

    public static byte[] unwrap(byte[] data) throws Exception {
        if (data.length == 93 && data[0] == 2 && Build.VERSION.SDK_INT >= 23)
            return Modern.open(keys(), data);
        if (data.length > 64 && data.length <= 513 && data[0] == 1 && Build.VERSION.SDK_INT >= 18)
            return Legacy.open(keys(), data);
        return null;
    }

    public static void clear() throws Exception {
        KeyStore store = keys();
        if (store.containsAlias(MODERN)) store.deleteEntry(MODERN);
        if (store.containsAlias(OLD)) store.deleteEntry(OLD);
    }

    private static final class Modern {
        static byte[] wrap(KeyStore store, byte[] key) throws Exception {
            if (!store.containsAlias(MODERN)) {
                KeyGenerator generator = KeyGenerator.getInstance("AES", PROVIDER);
                generator.init(new KeyGenParameterSpec.Builder(MODERN,
                    KeyProperties.PURPOSE_ENCRYPT | KeyProperties.PURPOSE_DECRYPT)
                    .setKeySize(256).setBlockModes(KeyProperties.BLOCK_MODE_GCM)
                    .setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE).build());
                generator.generateKey();
            }
            Cipher cipher = Cipher.getInstance("AES/GCM/NoPadding");
            cipher.init(Cipher.ENCRYPT_MODE, store.getKey(MODERN, null));
            byte[] iv = cipher.getIV(), payload = cipher.doFinal(key);
            if (iv.length != 12 || payload.length != 80) return null;
            byte[] out = new byte[93];
            out[0] = 2;
            System.arraycopy(iv, 0, out, 1, iv.length);
            System.arraycopy(payload, 0, out, 13, payload.length);
            return out;
        }
        static byte[] open(KeyStore store, byte[] data) throws Exception {
            Cipher cipher = Cipher.getInstance("AES/GCM/NoPadding");
            cipher.init(Cipher.DECRYPT_MODE, store.getKey(MODERN, null),
                new GCMParameterSpec(128, Arrays.copyOfRange(data, 1, 13)));
            return cipher.doFinal(data, 13, data.length - 13);
        }
    }

    // Android 4.3–5.1 has Keystore key pairs but no Keystore AES support.
    @SuppressWarnings("deprecation")
    private static final class Legacy {
        static byte[] wrap(Context context, KeyStore store, byte[] key) throws Exception {
            if (!store.containsAlias(OLD)) {
                Calendar start = Calendar.getInstance(), end = Calendar.getInstance();
                end.add(Calendar.YEAR, 30);
                KeyPairGenerator generator = KeyPairGenerator.getInstance("RSA", PROVIDER);
                generator.initialize(new KeyPairGeneratorSpec.Builder(context)
                    .setAlias(OLD).setSubject(new X500Principal("CN=OpenRotMG"))
                    .setSerialNumber(BigInteger.ONE).setStartDate(start.getTime())
                    .setEndDate(end.getTime()).build());
                generator.generateKeyPair();
            }
            Cipher cipher = Cipher.getInstance("RSA/ECB/PKCS1Padding");
            cipher.init(Cipher.ENCRYPT_MODE, store.getCertificate(OLD).getPublicKey());
            byte[] payload = cipher.doFinal(key), out = new byte[1 + payload.length];
            out[0] = 1;
            System.arraycopy(payload, 0, out, 1, payload.length);
            return out;
        }
        static byte[] open(KeyStore store, byte[] data) throws Exception {
            Cipher cipher = Cipher.getInstance("RSA/ECB/PKCS1Padding");
            cipher.init(Cipher.DECRYPT_MODE, store.getKey(OLD, null));
            return cipher.doFinal(data, 1, data.length - 1);
        }
    }
}
