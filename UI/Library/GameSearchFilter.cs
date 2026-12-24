using System;
using System.Collections.Generic;
using System.Text;
using ZenithOptimizer.Models;

namespace ZenithOptimizer.UI.Library
{
    public static class GameSearchFilter
    {
        private static bool MatchesQuery(GameProfile p, string query)
        {
            if (p.Id != null && p.Id.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (p.Name != null && p.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (p.PrimaryProcessName != null && p.PrimaryProcessName.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (p.Category != null && p.Category.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (p.TargetPacing != null && p.TargetPacing.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (p.OptimizationBadge != null && p.OptimizationBadge.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (p.ProcessNames != null)
            {
                for (int i = 0; i < p.ProcessNames.Count; i++)
                {
                    string proc = p.ProcessNames[i];
                    if (proc != null && proc.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) return true;
                }
            }
            return false;
        }

        public static List<GameProfile> FilterProfiles(IEnumerable<GameProfile> allProfiles, string searchQuery, out int totalInstalledCount)
        {
            var profilesList = new List<GameProfile>();
            totalInstalledCount = 0;
            if (allProfiles == null) return profilesList;

            string query = string.IsNullOrEmpty(searchQuery) ? null : searchQuery.Trim();
            bool hasQuery = !string.IsNullOrEmpty(query);

            foreach (var p in allProfiles)
            {
                if (p == null) continue;
                if (p.IsInstalled || p.IsCustom || p.IsActive)
                {
                    totalInstalledCount++;
                    if (!hasQuery || MatchesQuery(p, query))
                    {
                        profilesList.Add(p);
                    }
                }
            }

            return profilesList;
        }

        public static void SortProfiles(List<GameProfile> profiles, string sortMode, List<string> customOrder)
        {
            if (profiles == null || profiles.Count <= 1) return;
            string mode = sortMode ?? "Custom";

            if (mode == "Custom" || (mode == "Installed" && customOrder != null && customOrder.Count > 0))
            {
                Dictionary<string, int> orderIndex = null;
                if (customOrder != null && customOrder.Count > 0)
                {
                    orderIndex = new Dictionary<string, int>(customOrder.Count, StringComparer.Ordinal);
                    for (int i = 0; i < customOrder.Count; i++)
                    {
                        string id = customOrder[i];
                        if (id != null && !orderIndex.ContainsKey(id))
                        {
                            orderIndex[id] = i;
                        }
                    }
                }

                profiles.Sort(delegate(GameProfile a, GameProfile b)
                {
                    int indexA = -1;
                    int indexB = -1;
                    if (orderIndex != null)
                    {
                        if (a.Id == null || !orderIndex.TryGetValue(a.Id, out indexA)) indexA = -1;
                        if (b.Id == null || !orderIndex.TryGetValue(b.Id, out indexB)) indexB = -1;
                    }
                    if (indexA == -1 && indexB == -1) return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
                    if (indexA == -1) return 1;
                    if (indexB == -1) return -1;
                    return indexA.CompareTo(indexB);
                });
            }
            else if (mode == "Name")
            {
                profiles.Sort(delegate(GameProfile a, GameProfile b)
                {
                    return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
                });
            }
            else if (mode == "Active")
            {
                profiles.Sort(delegate(GameProfile a, GameProfile b)
                {
                    if (a.IsActive != b.IsActive) return b.IsActive.CompareTo(a.IsActive);
                    if (a.IsFavorite != b.IsFavorite) return b.IsFavorite.CompareTo(a.IsFavorite);
                    return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
                });
            }
            else
            {
                profiles.Sort(delegate(GameProfile a, GameProfile b)
                {
                    if (a.IsFavorite != b.IsFavorite) return b.IsFavorite.CompareTo(a.IsFavorite);
                    if (a.IsActive != b.IsActive) return b.IsActive.CompareTo(a.IsActive);
                    return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
                });
            }
        }

        public static string ComputeRenderSignature(List<GameProfile> profiles, string viewMode, string sortMode, string searchQuery, bool isDarkMode)
        {
            var sb = new StringBuilder(256);
            sb.Append(viewMode ?? "").Append('|').Append(sortMode ?? "").Append('|')
              .Append(searchQuery ?? "").Append('|').Append(isDarkMode ? '1' : '0').Append('|');
            if (profiles != null)
            {
                sb.Append(profiles.Count);
                for (int i = 0; i < profiles.Count; i++)
                {
                    GameProfile p = profiles[i];
                    sb.Append(';').Append(p.Id).Append(':')
                      .Append(p.IsActive ? '1' : '0')
                      .Append(p.IsFavorite ? '1' : '0')
                      .Append(p.IsCustom ? '1' : '0')
                      .Append(p.IconImage != null ? '1' : '0');
                }
            }
            return sb.ToString();
        }

        public static string FormatCountBadge(int filteredCount, int totalInstalledCount, bool isSearchActive)
        {
            if (isSearchActive)
            {
                return string.Format("{0} of {1} Filtered", filteredCount, totalInstalledCount);
            }
            return string.Format("{0} Installed", filteredCount);
        }
    }
}
