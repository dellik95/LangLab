using LangLab.Content.Domain.Authoring;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

public interface ICmsRepository : ILessonEditor, IMediaLibrary, ICoursePackages, IContentIssues, IBlockTemplates;
