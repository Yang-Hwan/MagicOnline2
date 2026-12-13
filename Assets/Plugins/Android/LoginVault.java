package com.starloft.magic;

import android.app.Activity;
import android.security.keystore.KeyGenParameterSpec;
import android.security.keystore.KeyProperties;
import android.util.AtomicFile;
import java.io.File;
import java.io.FileOutputStream;
import java.security.KeyStore;
import java.util.Arrays;
import javax.crypto.Cipher;
import javax.crypto.KeyGenerator;
import javax.crypto.SecretKey;
import javax.crypto.spec.GCMParameterSpec;
import static java.nio.charset.StandardCharsets.UTF_8;

public final class LoginVault {
    private static final String ALIAS = "MagicCushion.Login.v1";
    private static SecretKey key() throws Exception {
        KeyStore store = KeyStore.getInstance("AndroidKeyStore");
        store.load(null);
        if (store.containsAlias(ALIAS)) return (SecretKey)store.getKey(ALIAS, null);
        KeyGenerator gen = KeyGenerator.getInstance("AES", "AndroidKeyStore");
        gen.init(new KeyGenParameterSpec.Builder(ALIAS, KeyProperties.PURPOSE_ENCRYPT | KeyProperties.PURPOSE_DECRYPT)
            .setBlockModes("GCM").setEncryptionPaddings("NoPadding").build());
        return gen.generateKey();
    }

    public static synchronized String read(Activity activity, String name) throws Exception {
        AtomicFile file = new AtomicFile(new File(activity.getNoBackupFilesDir(), name));
        if (!file.getBaseFile().exists() && !new File(file.getBaseFile() + ".bak").exists()) return "";
        byte[] bytes = file.readFully();
        Cipher c = Cipher.getInstance("AES/GCM/NoPadding");
        c.init(Cipher.DECRYPT_MODE, key(), new GCMParameterSpec(128, Arrays.copyOf(bytes, 12)));
        c.updateAAD(name.getBytes(UTF_8));
        return new String(c.doFinal(bytes, 12, bytes.length - 12), UTF_8);
    }

    public static synchronized String save(Activity activity, String name, String value) throws Exception {
        AtomicFile file = new AtomicFile(new File(activity.getNoBackupFilesDir(), name));
        if (value.isEmpty()) { file.delete(); return ""; }
        Cipher c = Cipher.getInstance("AES/GCM/NoPadding");
        c.init(Cipher.ENCRYPT_MODE, key());
        c.updateAAD(name.getBytes(UTF_8));
        byte[] data = c.doFinal(value.getBytes(UTF_8));
        FileOutputStream output = file.startWrite();
        try {
            output.write(c.getIV());
            output.write(data);
            file.finishWrite(output);
        } catch (Exception e) {
            file.failWrite(output);
            throw e;
        }
        return "";
    }
}
