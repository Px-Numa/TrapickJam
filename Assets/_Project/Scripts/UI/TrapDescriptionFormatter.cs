using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

public static class TrapDescriptionFormatter
{
    private const BindingFlags InstanceFieldFlags =
        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly HashSet<int> WarnedMissingDamageTrapIds = new HashSet<int>();

    public static string BuildOverviewText(TrapInstance trapInstance)
    {
        string attackPower = GetTrapDamageText(trapInstance);
        string overview = trapInstance != null ? trapInstance.Overview : "";

        if (string.IsNullOrWhiteSpace(overview))
        {
            return $"<b><size=125%>攻撃力：{attackPower}</size></b>";
        }

        return $"<b><size=125%>攻撃力：{attackPower}</size></b>\n{overview}";
    }

    public static string BuildShortOverviewText(TrapInstance trapInstance)
    {
        string attackPower = GetTrapDamageText(trapInstance);
        string overview = trapInstance != null ? GetFirstOverviewLine(trapInstance.Overview) : "";

        if (string.IsNullOrWhiteSpace(overview))
        {
            return $"<b><size=125%>攻撃力：{attackPower}</size></b>";
        }

        return $"<b><size=125%>攻撃力：{attackPower}</size></b>\n{overview}";
    }

    private static string GetFirstOverviewLine(string overview)
    {
        if (string.IsNullOrWhiteSpace(overview))
        {
            return "";
        }

        string normalized = overview.Replace("\r\n", "\n").Replace('\r', '\n');
        int lineBreakIndex = normalized.IndexOf('\n');

        if (lineBreakIndex < 0)
        {
            return normalized.Trim();
        }

        return normalized.Substring(0, lineBreakIndex).Trim();
    }

    private static string GetTrapDamageText(TrapInstance trapInstance)
    {
        if (trapInstance == null)
        {
            return "-";
        }

        MonoBehaviour[] behaviours = trapInstance.GetComponents<MonoBehaviour>();

        foreach (MonoBehaviour behaviour in behaviours)
        {
            if (behaviour == null || behaviour is TrapInstance)
            {
                continue;
            }

            FieldInfo damageField = behaviour.GetType().GetField("_damage", InstanceFieldFlags);

            if (damageField == null)
            {
                continue;
            }

            object value = damageField.GetValue(behaviour);

            if (value is int intValue)
            {
                return intValue.ToString();
            }

            if (value is float floatValue)
            {
                return floatValue.ToString("0.#");
            }
        }

        WarnMissingDamageField(trapInstance);
        return "-";
    }

    private static void WarnMissingDamageField(TrapInstance trapInstance)
    {
        if (trapInstance == null || !WarnedMissingDamageTrapIds.Add(trapInstance.GetInstanceID()))
        {
            return;
        }

        Debug.LogWarning(
            $"TrapDescriptionFormatter: {trapInstance.DisplayName} のトラップスクリプトから攻撃力を取得できません。"
            + "攻撃力表示には _damage (int/float) フィールドが必要です。",
            trapInstance);
    }
}
