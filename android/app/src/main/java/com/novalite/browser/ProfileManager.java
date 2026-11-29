package com.novalite.browser;

import android.content.Context;
import android.content.SharedPreferences;

import org.json.JSONArray;
import org.json.JSONObject;

import java.util.ArrayList;
import java.util.List;

public class ProfileManager {
    private static final String PREFS_PROFILES = "novalite_profiles";
    private static final String KEY_PROFILES_LIST = "profiles_list";
    private static final String KEY_ACTIVE_PROFILE_ID = "active_profile_id";
    public static final String DEFAULT_PROFILE_ID = "default";

    public static class ProfileItem {
        public final String id;
        public final String name;

        public ProfileItem(String id, String name) {
            this.id = id;
            this.name = name;
        }
    }

    private static SharedPreferences getPrefs(Context context) {
        return context.getSharedPreferences(PREFS_PROFILES, Context.MODE_PRIVATE);
    }

    public static String getProfilePrefsName(String profileId) {
        if (profileId == null || profileId.trim().isEmpty()) {
            return "novalite_profile_default";
        }
        return "novalite_profile_" + profileId;
    }

    public static String getActiveProfileId(Context context) {
        String id = getPrefs(context).getString(KEY_ACTIVE_PROFILE_ID, DEFAULT_PROFILE_ID);
        if (id == null || id.trim().isEmpty()) {
            return DEFAULT_PROFILE_ID;
        }
        return id;
    }

    public static String getActiveProfileName(Context context) {
        String activeId = getActiveProfileId(context);
        for (ProfileItem item : getProfiles(context)) {
            if (item.id.equals(activeId)) {
                return item.name;
            }
        }
        return "Default";
    }

    public static void setActiveProfile(Context context, String profileId) {
        if (profileId == null || profileId.trim().isEmpty()) {
            profileId = DEFAULT_PROFILE_ID;
        }
        getPrefs(context).edit().putString(KEY_ACTIVE_PROFILE_ID, profileId).commit();
    }

    public static List<ProfileItem> getProfiles(Context context) {
        List<ProfileItem> list = new ArrayList<>();
        boolean hasDefault = false;
        try {
            String raw = getPrefs(context).getString(KEY_PROFILES_LIST, "[]");
            JSONArray arr = new JSONArray(raw);
            for (int i = 0; i < arr.length(); i++) {
                JSONObject obj = arr.getJSONObject(i);
                String id = obj.optString("id", "");
                String name = obj.optString("name", "");
                if (!id.isEmpty() && !name.isEmpty()) {
                    if (DEFAULT_PROFILE_ID.equals(id)) {
                        hasDefault = true;
                    }
                    list.add(new ProfileItem(id, name));
                }
            }
        } catch (Exception ignored) {}

        if (!hasDefault) {
            list.add(0, new ProfileItem(DEFAULT_PROFILE_ID, "Default"));
            saveProfiles(context, list);
        }
        return list;
    }

    private static void saveProfiles(Context context, List<ProfileItem> list) {
        try {
            JSONArray arr = new JSONArray();
            for (ProfileItem item : list) {
                JSONObject obj = new JSONObject();
                obj.put("id", item.id);
                obj.put("name", item.name);
                arr.put(obj);
            }
            getPrefs(context).edit().putString(KEY_PROFILES_LIST, arr.toString()).commit();
        } catch (Exception ignored) {}
    }

    public static ProfileItem createProfile(Context context, String rawName) {
        if (rawName == null) return null;
        String cleanName = rawName.trim();
        if (cleanName.isEmpty()) return null;

        List<ProfileItem> list = getProfiles(context);
        for (ProfileItem item : list) {
            if (item.name.equalsIgnoreCase(cleanName)) {
                return null;
            }
        }

        String id = cleanName.toLowerCase().replaceAll("[^a-z0-9_]+", "_");
        if (id.isEmpty() || DEFAULT_PROFILE_ID.equals(id)) {
            id = "profile_" + System.currentTimeMillis();
        }
        for (ProfileItem item : list) {
            if (item.id.equals(id)) {
                id = id + "_" + System.currentTimeMillis();
                break;
            }
        }

        ProfileItem created = new ProfileItem(id, cleanName);
        list.add(created);
        saveProfiles(context, list);
        return created;
    }

    public static boolean deleteProfile(Context context, String profileId) {
        if (profileId == null || DEFAULT_PROFILE_ID.equals(profileId)) {
            return false;
        }
        List<ProfileItem> list = getProfiles(context);
        boolean removed = false;
        for (int i = list.size() - 1; i >= 0; i--) {
            if (list.get(i).id.equals(profileId)) {
                list.remove(i);
                removed = true;
            }
        }
        if (removed) {
            saveProfiles(context, list);
            if (profileId.equals(getActiveProfileId(context))) {
                setActiveProfile(context, DEFAULT_PROFILE_ID);
            }
        }
        return removed;
    }

    public static boolean renameProfile(Context context, String profileId, String newName) {
        if (profileId == null || DEFAULT_PROFILE_ID.equalsIgnoreCase(profileId)) return false;
        if (newName == null) return false;
        String cleanName = newName.trim();
        if (cleanName.isEmpty()) return false;

        List<ProfileItem> list = getProfiles(context);
        for (ProfileItem item : list) {
            if (!item.id.equals(profileId) && item.name.equalsIgnoreCase(cleanName)) {
                return false;
            }
        }
        boolean updated = false;
        for (int i = 0; i < list.size(); i++) {
            if (list.get(i).id.equals(profileId)) {
                list.set(i, new ProfileItem(profileId, cleanName));
                updated = true;
                break;
            }
        }
        if (updated) saveProfiles(context, list);
        return updated;
    }

    private static final int[] PROFILE_PALETTE = new int[] {
        0xFF38BDF8, // Sky Blue
        0xFF34D399, // Emerald
        0xFFFB923C, // Orange
        0xFFA78BFA, // Violet
        0xFFF472B6, // Pink
        0xFFFACC15, // Yellow
        0xFF2DD4BF, // Teal
        0xFFF87171, // Coral Red
        0xFF818CF8, // Indigo
        0xFFA3E635, // Lime
        0xFFE879F9, // Fuchsia
        0xFF22D3EE  // Cyan
    };

    public static int getProfileColor(String profileId) {
        if (profileId == null || profileId.trim().isEmpty() ||
            DEFAULT_PROFILE_ID.equalsIgnoreCase(profileId.trim())) {
            return 0xFF334155; // Netral bawaan tema
        }
        String normalized = profileId.trim().toLowerCase();
        long hash = 2166136261L;
        for (int i = 0; i < normalized.length(); i++) {
            hash ^= normalized.charAt(i);
            hash = (hash * 16777619L) & 0xFFFFFFFFL;
        }
        int index = (int) (hash % PROFILE_PALETTE.length);
        return PROFILE_PALETTE[index];
    }

    public static int blendColor(int baseColor, int tintColor, float tintRatio) {
        if (tintRatio < 0f) tintRatio = 0f;
        if (tintRatio > 1f) tintRatio = 1f;
        int br = (baseColor >> 16) & 0xFF;
        int bg = (baseColor >> 8) & 0xFF;
        int bb = baseColor & 0xFF;
        int tr = (tintColor >> 16) & 0xFF;
        int tg = (tintColor >> 8) & 0xFF;
        int tb = tintColor & 0xFF;
        int r = (int) (br * (1f - tintRatio) + tr * tintRatio);
        int g = (int) (bg * (1f - tintRatio) + tg * tintRatio);
        int b = (int) (bb * (1f - tintRatio) + tb * tintRatio);
        return (0xFF << 24) | (r << 16) | (g << 8) | b;
    }
}
