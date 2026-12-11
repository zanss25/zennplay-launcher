using Avalonia.Threading;
using CommunityToolkit.Mvvm.Messaging;
using Dapper;
using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using System.Threading.Tasks;
using zennplay_launcher.Models;
using zennplay_launcher.Services.Messages;
using zennplay_launcher.Services.Repositories;

namespace zennplay_launcher.Services
{
    public sealed class AppLibraryService
    {
        public static AppLibraryService Instance { get; } = new();

        private readonly AppRepository _repo = new();
        private readonly SectionRepository _sectionRepo = new();
        private List<AppModel> _all = [];
        private List<SectionModel> _sections = [];

        public IReadOnlyList<AppModel> All => _all;
        public IReadOnlyList<SectionModel> Sections => _sections;
        public event EventHandler? Changed;

        private AppLibraryService()
        {
            WeakReferenceMessenger.Default.Register<SectionsUpdatedMessage>(this, (_, _) =>
            {
                _ = ReloadSectionsAsync();
            });
        }

        public void NotifyChanged()
        {
            if (Dispatcher.UIThread.CheckAccess())
            {
                Changed?.Invoke(this, EventArgs.Empty);
            }
            else
            {
                Dispatcher.UIThread.Post(() => Changed?.Invoke(this, EventArgs.Empty));
            }
        }

        public async Task ReloadAsync(bool notify = true)
        {
            var appsTask = _repo.GetAppsFilteredAsync(new AppFilterCriteria());
            var sectionsTask = _sectionRepo.GetAllSectionsAsync();
            await Task.WhenAll(appsTask, sectionsTask);

            var apps = appsTask.Result.ToList();
            await PopulateRelationsAsync(apps);
            _all = apps;
            _sections = sectionsTask.Result.ToList();

            if (notify)
            {
                NotifyChanged();
            }
        }

        public async Task ReloadSectionsAsync(bool notify = true)
        {
            _sections = (await _sectionRepo.GetAllSectionsAsync()).ToList();

            if (notify)
            {
                NotifyChanged();
            }
        }

        public IEnumerable<AppModel> InSection(Guid sectionId) =>
            _all.Where(a => a.SectionIds.Contains(sectionId));

        public Task<AppModel?> GetAppDraftAsync(Guid appId) =>
            _repo.GetAppByIdAsync(appId);

        public Task<List<AppActionModel>> GetAppActionsAsync(Guid appId) =>
            _repo.GetAppActionsAsync(appId);

        public async Task<Guid> AddAppAsync(AppModel app,
                                            List<AppActionModel>? actions = null,
                                            List<AppLinkModel>? links = null,
                                            List<Guid>? sectionIds = null,
                                            List<Guid>? seriesIds = null,
                                            List<Guid>? genreIds = null,
                                            List<Guid>? tagIds = null,
                                            List<Guid>? developerIds = null,
                                            List<Guid>? publisherIds = null,
                                            List<Guid>? platformIds = null,
                                            List<Guid>? ageRatingIds = null,
                                            bool notify = true)
        {
            Guid id = await _repo.AddAppAsync(
                app, actions, links,
                sectionIds, seriesIds, genreIds, tagIds,
                developerIds, publisherIds, platformIds, ageRatingIds);

            if (sectionIds != null) app.SectionIds = [.. sectionIds];
            if (seriesIds != null) app.SeriesIds = [.. seriesIds];
            if (genreIds != null) app.GenreIds = [.. genreIds];
            if (tagIds != null) app.TagIds = [.. tagIds];
            if (developerIds != null) app.DeveloperIds = [.. developerIds];
            if (publisherIds != null) app.PublisherIds = [.. publisherIds];
            if (platformIds != null) app.PlatformIds = [.. platformIds];
            if (ageRatingIds != null) app.AgeRatingIds = [.. ageRatingIds];

            _all.Add(app);

            if (notify)
            {
                NotifyChanged();
            }

            return id;
        }

        public async Task<bool> UpdateAppAsync(AppModel app,
                                               List<AppActionModel>? actions = null,
                                               List<AppLinkModel>? links = null,
                                               List<Guid>? sectionIds = null,
                                               List<Guid>? seriesIds = null,
                                               List<Guid>? genreIds = null,
                                               List<Guid>? tagIds = null,
                                               List<Guid>? developerIds = null,
                                               List<Guid>? publisherIds = null,
                                               List<Guid>? platformIds = null,
                                               List<Guid>? ageRatingIds = null,
                                               bool notify = true)
        {
            bool success = await _repo.UpdateAppAsync(
                app, actions, links,
                sectionIds, seriesIds, genreIds, tagIds,
                developerIds, publisherIds, platformIds, ageRatingIds);

            if (!success) return false;

            var fresh = await _repo.GetAppByIdAsync(app.Id);
            if (fresh != null)
            {
                ReplaceInMemory(fresh);
            }

            if (notify)
            {
                NotifyChanged();
            }

            return true;
        }

        public async Task SetPinnedAsync(Guid appId, bool isPinned)
        {
            var draft = await _repo.GetAppByIdAsync(appId);
            if (draft == null) return;

            draft.IsPinned = isPinned;
            bool success = await _repo.UpdateAppAsync(draft);
            if (!success) return;

            var existing = _all.FirstOrDefault(a => a.Id == appId);
            if (existing != null)
            {
                existing.IsPinned = isPinned;
            }

            NotifyChanged();
        }

        public async Task<bool> SoftDeleteAppAsync(Guid appId)
        {
            bool success = await _repo.SoftDeleteAppAsync(appId);
            if (!success) return false;

            _all.RemoveAll(a => a.Id == appId);
            NotifyChanged();
            return true;
        }

        public async Task<bool> HardDeleteAppAsync(Guid appId, bool notify = true)
        {
            bool success = await _repo.HardDeleteAppAsync(appId);
            if (!success) return false;

            _all.RemoveAll(a => a.Id == appId);

            if (notify)
            {
                NotifyChanged();
            }

            return true;
        }

        public async Task<bool> MoveAppBetweenSectionsAsync(Guid appId, Guid? sourceSectionId, Guid? targetSectionId)
        {
            bool moved = await _sectionRepo.MoveAppBetweenSectionsAsync(appId, sourceSectionId, targetSectionId);
            if (!moved) return false;

            var app = _all.FirstOrDefault(a => a.Id == appId);
            if (app != null)
            {
                if (sourceSectionId.HasValue)
                    app.SectionIds.Remove(sourceSectionId.Value);
                if (targetSectionId.HasValue && !app.SectionIds.Contains(targetSectionId.Value))
                    app.SectionIds.Add(targetSectionId.Value);
            }

            NotifyChanged();
            return true;
        }

        public async Task<bool> AssignAppToSectionAsync(Guid appId, Guid targetSectionId)
        {
            bool assigned = await _sectionRepo.AssignUnassignedAppToSectionAsync(appId, targetSectionId);
            if (!assigned) return false;

            var app = _all.FirstOrDefault(a => a.Id == appId);
            if (app != null && !app.SectionIds.Contains(targetSectionId))
            {
                app.SectionIds.Add(targetSectionId);
            }

            NotifyChanged();
            return true;
        }

        public async Task<bool> RemoveAppFromSectionAsync(Guid appId, Guid sectionId)
        {
            bool removed = await _sectionRepo.RemoveAppFromSectionAsync(appId, sectionId);
            if (!removed) return false;

            var app = _all.FirstOrDefault(a => a.Id == appId);
            app?.SectionIds.Remove(sectionId);

            NotifyChanged();
            return true;
        }

        public async Task RefreshAppStatsAsync(Guid appId)
        {
            var fresh = await _repo.GetAppByIdAsync(appId);
            if (fresh != null)
            {
                ReplaceInMemory(fresh);
                NotifyChanged();
            }
        }

        public static IEnumerable<AppModel> Sort(IEnumerable<AppModel> src, AppSortBy by, SortDirection dir, bool pinnedFirst = false)
        {
            bool desc = dir == SortDirection.Descending;

            static string TitleKey(AppModel a) =>
                string.IsNullOrWhiteSpace(a.SortingTitle) ? a.Title : a.SortingTitle;

            IEnumerable<AppModel> sorted;

            if (by == AppSortBy.Title)
            {
                sorted = desc
                    ? src.OrderByDescending(TitleKey, StringComparer.CurrentCultureIgnoreCase)
                    : src.OrderBy(TitleKey, StringComparer.CurrentCultureIgnoreCase);
            }
            else if (by == AppSortBy.UserRating)
            {
                var list = src.ToList();
                var withValue = list.Where(a => a.UserRating >= 0);
                var withoutValue = list.Where(a => a.UserRating < 0)
                    .OrderBy(TitleKey, StringComparer.CurrentCultureIgnoreCase);

                var ordered = desc
                    ? withValue.OrderByDescending(a => a.UserRating).ThenBy(TitleKey, StringComparer.CurrentCultureIgnoreCase)
                    : withValue.OrderBy(a => a.UserRating).ThenBy(TitleKey, StringComparer.CurrentCultureIgnoreCase);

                sorted = ordered.Concat(withoutValue);
            }
            else if (by == AppSortBy.LastLaunched)
            {
                var list = src.ToList();
                var withValue = list.Where(a => a.LastLaunched.HasValue);
                var withoutValue = list.Where(a => !a.LastLaunched.HasValue)
                    .OrderBy(TitleKey, StringComparer.CurrentCultureIgnoreCase);

                var ordered = desc
                    ? withValue.OrderByDescending(a => a.LastLaunched!.Value).ThenBy(TitleKey, StringComparer.CurrentCultureIgnoreCase)
                    : withValue.OrderBy(a => a.LastLaunched!.Value).ThenBy(TitleKey, StringComparer.CurrentCultureIgnoreCase);

                sorted = ordered.Concat(withoutValue);
            }
            else if (by == AppSortBy.LaunchTimes)
            {
                sorted = desc
                    ? src.OrderByDescending(a => a.LaunchTimes).ThenBy(TitleKey, StringComparer.CurrentCultureIgnoreCase)
                    : src.OrderBy(a => a.LaunchTimes).ThenBy(TitleKey, StringComparer.CurrentCultureIgnoreCase);
            }
            else
            {
                Func<AppModel, string?> strKey = by switch
                {
                    AppSortBy.ReleaseDate => a => a.ReleaseDate,
                    AppSortBy.CreatedAt => a => a.CreatedAt,
                    AppSortBy.CompletionStatus => a => a.CompletionStatus,
                    AppSortBy.AppDir => a => a.AppDir,
                    _ => TitleKey
                };

                var list = src.ToList();
                var withValue = list.Where(a => !string.IsNullOrWhiteSpace(strKey(a)));
                var withoutValue = list.Where(a => string.IsNullOrWhiteSpace(strKey(a)))
                    .OrderBy(TitleKey, StringComparer.CurrentCultureIgnoreCase);

                var ordered = desc
                    ? withValue.OrderByDescending(strKey, StringComparer.CurrentCultureIgnoreCase).ThenBy(TitleKey, StringComparer.CurrentCultureIgnoreCase)
                    : withValue.OrderBy(strKey, StringComparer.CurrentCultureIgnoreCase).ThenBy(TitleKey, StringComparer.CurrentCultureIgnoreCase);

                sorted = ordered.Concat(withoutValue);
            }

            return pinnedFirst ? sorted.OrderByDescending(a => a.IsPinned) : sorted;
        }

        private void ReplaceInMemory(AppModel fresh)
        {
            int idx = _all.FindIndex(a => a.Id == fresh.Id);
            if (idx >= 0)
            {
                _all[idx] = fresh;
            }
            else if (!fresh.IsDeleted)
            {
                _all.Add(fresh);
            }
        }

        private static async Task PopulateRelationsAsync(List<AppModel> apps)
        {
            if (apps.Count == 0) return;

            var byId = apps.ToDictionary(a => a.Id);

            await using var conn = (DbConnection)DatabaseHelper.GetOpenConnection();

            var secRows = await conn.QueryAsync<(Guid AppId, Guid RelId)>("SELECT app_id AS AppId, section_id AS RelId FROM app_sections;");
            foreach (var (appId, relId) in secRows)
                if (byId.TryGetValue(appId, out var app)) app.SectionIds.Add(relId);

            var genRows = await conn.QueryAsync<(Guid AppId, Guid RelId)>("SELECT app_id AS AppId, genre_id AS RelId FROM app_genres;");
            foreach (var (appId, relId) in genRows)
                if (byId.TryGetValue(appId, out var app)) app.GenreIds.Add(relId);

            var platRows = await conn.QueryAsync<(Guid AppId, Guid RelId)>("SELECT app_id AS AppId, platform_id AS RelId FROM app_platforms;");
            foreach (var (appId, relId) in platRows)
                if (byId.TryGetValue(appId, out var app)) app.PlatformIds.Add(relId);

            var tagRows = await conn.QueryAsync<(Guid AppId, Guid RelId)>("SELECT app_id AS AppId, tag_id AS RelId FROM app_tags;");
            foreach (var (appId, relId) in tagRows)
                if (byId.TryGetValue(appId, out var app)) app.TagIds.Add(relId);
        }
    }
}
