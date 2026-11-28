package com.novalite.browser;

import android.content.Context;
import android.content.Intent;
import android.content.pm.PackageManager;
import android.net.ConnectivityManager;
import android.net.Network;
import android.net.NetworkCapabilities;
import android.net.NetworkInfo;
import android.os.Build;
import android.provider.Settings;

public class VpnHelper {
    public static boolean isVpnActive(Context context) {
        try {
            ConnectivityManager cm = (ConnectivityManager) context.getSystemService(Context.CONNECTIVITY_SERVICE);
            if (cm == null) return false;

            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.M) {
                Network activeNetwork = cm.getActiveNetwork();
                if (activeNetwork == null) return false;
                NetworkCapabilities caps = cm.getNetworkCapabilities(activeNetwork);
                return caps != null && caps.hasTransport(NetworkCapabilities.TRANSPORT_VPN);
            } else {
                @SuppressWarnings("deprecation")
                NetworkInfo vpnInfo = cm.getNetworkInfo(ConnectivityManager.TYPE_VPN);
                return vpnInfo != null && vpnInfo.isConnectedOrConnecting();
            }
        } catch (Exception ignored) {
            return false;
        }
    }

    public static void openVpnAppOrSettings(Context context) {
        PackageManager pm = context.getPackageManager();
        String[] vpnPackages = new String[] {
                "com.wireguard.android",
                "net.openvpn.openvpn"
        };

        for (String pkg : vpnPackages) {
            try {
                Intent launchIntent = pm.getLaunchIntentForPackage(pkg);
                if (launchIntent != null) {
                    launchIntent.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK);
                    context.startActivity(launchIntent);
                    return;
                }
            } catch (Exception ignored) {}
        }

        try {
            Intent settingsIntent = new Intent(Settings.ACTION_VPN_SETTINGS);
            settingsIntent.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK);
            context.startActivity(settingsIntent);
        } catch (Exception ignored) {}
    }
}
