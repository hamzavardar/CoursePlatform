using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using CoursePlatform.Data;
using CoursePlatform.Models;
using CoursePlatform.Services;
using CoursePlatform.ViewModels;

namespace CoursePlatform.Controllers;

[Authorize(Roles = "Teacher")]
public class TeacherController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IFileService _fileService;

    public TeacherController(ApplicationDbContext context, IFileService fileService)
    {
        _context = context;
        _fileService = fileService;
    }

    public async Task<IActionResult> Index()
    {
        var teacherId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(teacherId))
            return RedirectToAction("Login", "Account");

        var courses = await _context.Courses
            .AsNoTracking()
            .Where(c => c.TeacherId == teacherId)
            .Include(c => c.Category)
            .Include(c => c.Lessons)
            .Include(c => c.Enrollments)
            .OrderByDescending(c => c.CreatedAt)
            .ToListAsync();

        return View(courses);
    }

    public async Task<IActionResult> CreateCourse()
    {
        var teacherId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(teacherId))
            return RedirectToAction("Login", "Account");

        var categories = await _context.Categories.AsNoTracking().ToListAsync();
        ViewBag.Categories = new SelectList(categories, "Id", "Name");
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateCourse(CreateCourseViewModel model)
    {
        var teacherId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(teacherId))
            return RedirectToAction("Login", "Account");

        var trimmedTitle = model.Title?.Trim() ?? string.Empty;
        if (trimmedTitle.Length > 200)
            ModelState.AddModelError(nameof(model.Title), "Kurs başlığı en fazla 200 karakter olabilir.");

        var categoryExists = await _context.Categories
            .AsNoTracking()
            .AnyAsync(c => c.Id == model.CategoryId);

        if (!categoryExists)
            ModelState.AddModelError(nameof(model.CategoryId), "Seçilen kategori bulunamadı.");

        string? coverImagePath = null;

        if (ModelState.IsValid && model.CoverImage != null)
        {
            var uploadResult = await _fileService.UploadImageAsync(model.CoverImage);
            if (!uploadResult.IsValid || string.IsNullOrEmpty(uploadResult.FilePath))
            {
                ModelState.AddModelError("CoverImage", uploadResult.ErrorMessage ?? "Görsel yüklenemedi.");
            }
            else if (uploadResult.FilePath.Length > 500)
            {
                _fileService.DeleteFile(uploadResult.FilePath);
                ModelState.AddModelError("CoverImage", "Görsel yolu en fazla 500 karakter olabilir.");
            }
            else
            {
                coverImagePath = uploadResult.FilePath;
            }
        }

        if (ModelState.IsValid)
        {
            var course = new Course
            {
                Title = trimmedTitle,
                Description = model.Description?.Trim() ?? string.Empty,
                Price = 0,
                CategoryId = model.CategoryId,
                TeacherId = teacherId,
                CoverImageUrl = coverImagePath,
                CreatedAt = DateTime.UtcNow
            };

            _context.Courses.Add(course);

            try
            {
                await _context.SaveChangesAsync();
            }
            catch
            {
                if (!string.IsNullOrEmpty(coverImagePath))
                    _fileService.DeleteFile(coverImagePath);
                throw;
            }

            return RedirectToAction(nameof(Index));
        }

        ViewBag.Categories = new SelectList(await _context.Categories.AsNoTracking().ToListAsync(), "Id", "Name", model.CategoryId);
        return View(model);
    }

    public async Task<IActionResult> EditCourse(int id)
    {
        var teacherId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(teacherId))
            return RedirectToAction("Login", "Account");

        var course = await _context.Courses
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == id && c.TeacherId == teacherId);

        if (course == null) return NotFound();

        var viewModel = new EditCourseViewModel
        {
            Id = course.Id,
            Title = course.Title,
            Description = course.Description,
            CategoryId = course.CategoryId,
            CurrentCoverImageUrl = course.CoverImageUrl
        };

        ViewBag.Categories = new SelectList(await _context.Categories.AsNoTracking().ToListAsync(), "Id", "Name", course.CategoryId);
        return View(viewModel);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditCourse(EditCourseViewModel model)
    {
        var teacherId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(teacherId))
            return RedirectToAction("Login", "Account");

        var course = await _context.Courses
            .FirstOrDefaultAsync(c => c.Id == model.Id && c.TeacherId == teacherId);

        if (course == null) return NotFound();

        var trimmedTitle = model.Title?.Trim() ?? string.Empty;
        if (trimmedTitle.Length > 200)
            ModelState.AddModelError(nameof(model.Title), "Kurs başlığı en fazla 200 karakter olabilir.");

        var categoryExists = await _context.Categories
            .AsNoTracking()
            .AnyAsync(c => c.Id == model.CategoryId);

        if (!categoryExists)
            ModelState.AddModelError(nameof(model.CategoryId), "Seçilen kategori bulunamadı.");

        string? newCoverImagePath = null;
        var oldCoverImageUrl = course.CoverImageUrl;

        if (ModelState.IsValid && model.NewCoverImage != null)
        {
            var uploadResult = await _fileService.UploadImageAsync(model.NewCoverImage);
            if (!uploadResult.IsValid || string.IsNullOrEmpty(uploadResult.FilePath))
            {
                ModelState.AddModelError("NewCoverImage", uploadResult.ErrorMessage ?? "Görsel yüklenemedi.");
            }
            else if (uploadResult.FilePath.Length > 500)
            {
                _fileService.DeleteFile(uploadResult.FilePath);
                ModelState.AddModelError("NewCoverImage", "Görsel yolu en fazla 500 karakter olabilir.");
            }
            else
            {
                newCoverImagePath = uploadResult.FilePath;
            }
        }

        if (ModelState.IsValid)
        {
            course.Title = trimmedTitle;
            course.Description = model.Description?.Trim() ?? string.Empty;
            course.CategoryId = model.CategoryId;

            if (newCoverImagePath != null)
                course.CoverImageUrl = newCoverImagePath;

            try
            {
                await _context.SaveChangesAsync();
            }
            catch
            {
                if (!string.IsNullOrEmpty(newCoverImagePath))
                    _fileService.DeleteFile(newCoverImagePath);
                throw;
            }

            if (newCoverImagePath != null && !string.IsNullOrEmpty(oldCoverImageUrl))
                _fileService.DeleteFile(oldCoverImageUrl);

            return RedirectToAction(nameof(CourseDetails), new { id = course.Id });
        }

        model.CurrentCoverImageUrl = oldCoverImageUrl;
        ViewBag.Categories = new SelectList(await _context.Categories.AsNoTracking().ToListAsync(), "Id", "Name", model.CategoryId);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteCourse(int id)
    {
        var teacherId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(teacherId))
            return RedirectToAction("Login", "Account");

        var course = await _context.Courses
            .Include(c => c.Lessons)
            .FirstOrDefaultAsync(c => c.Id == id && c.TeacherId == teacherId);

        if (course == null) return NotFound();

        var coverImageUrl = course.CoverImageUrl;
        var lessonVideoUrls = course.Lessons
            .Select(l => l.VideoUrl)
            .Where(url => !string.IsNullOrEmpty(url))
            .ToList();

        try
        {
            _context.Courses.Remove(course);
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            TempData["ErrorMessage"] = "Bu kursa bağlı kayıtlar bulunduğu için kurs silinemez.";
            return RedirectToAction(nameof(CourseDetails), new { id });
        }

        if (!string.IsNullOrEmpty(coverImageUrl))
            _fileService.DeleteFile(coverImageUrl);

        foreach (var videoUrl in lessonVideoUrls)
            _fileService.DeleteFile(videoUrl);

        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> AddLesson(int courseId)
    {
        var teacherId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(teacherId))
            return RedirectToAction("Login", "Account");

        var course = await _context.Courses
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == courseId && c.TeacherId == teacherId);

        if (course == null) return NotFound();

        var maxOrder = await _context.Lessons
            .AsNoTracking()
            .Where(l => l.CourseId == courseId)
            .MaxAsync(l => (int?)l.Order) ?? 0;

        var viewModel = new AddLessonViewModel
        {
            CourseId = course.Id,
            CourseTitle = course.Title,
            Order = maxOrder + 1
        };

        return View(viewModel);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddLesson(AddLessonViewModel model)
    {
        var teacherId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(teacherId))
            return RedirectToAction("Login", "Account");

        var courseTitle = await _context.Courses
            .AsNoTracking()
            .Where(c => c.Id == model.CourseId && c.TeacherId == teacherId)
            .Select(c => c.Title)
            .FirstOrDefaultAsync();

        if (courseTitle == null) return NotFound();

        var trimmedTitle = model.Title?.Trim() ?? string.Empty;
        if (trimmedTitle.Length > 200)
            ModelState.AddModelError(nameof(model.Title), "Ders başlığı en fazla 200 karakter olabilir.");

        if (model.Order < 1)
            ModelState.AddModelError(nameof(model.Order), "Ders sırası en az 1 olmalıdır.");

        if (model.VideoFile == null)
            ModelState.AddModelError("VideoFile", "Video dosyası zorunludur.");

        if (model.Order >= 1 && await _context.Lessons
                .AsNoTracking()
                .AnyAsync(l => l.CourseId == model.CourseId && l.Order == model.Order))
        {
            ModelState.AddModelError(nameof(model.Order), "Bu sıra numarası bu kursta zaten kullanılıyor.");
        }

        string? videoPath = null;

        if (ModelState.IsValid && model.VideoFile != null)
        {
            var uploadResult = await _fileService.UploadVideoAsync(model.VideoFile);
            if (!uploadResult.IsValid || string.IsNullOrEmpty(uploadResult.FilePath))
            {
                ModelState.AddModelError("VideoFile", uploadResult.ErrorMessage ?? "Video yüklenemedi.");
            }
            else if (uploadResult.FilePath.Length > 500)
            {
                _fileService.DeleteFile(uploadResult.FilePath);
                ModelState.AddModelError("VideoFile", "Video yolu en fazla 500 karakter olabilir.");
            }
            else
            {
                videoPath = uploadResult.FilePath;
            }
        }

        if (ModelState.IsValid && !string.IsNullOrEmpty(videoPath))
        {
            var lesson = new Lesson
            {
                CourseId = model.CourseId,
                Title = trimmedTitle,
                Description = model.Description?.Trim() ?? string.Empty,
                Order = model.Order,
                VideoUrl = videoPath
            };

            _context.Lessons.Add(lesson);

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                _fileService.DeleteFile(videoPath);

                var orderExists = await _context.Lessons
                    .AsNoTracking()
                    .AnyAsync(l => l.CourseId == model.CourseId && l.Order == model.Order);

                if (orderExists)
                {
                    ModelState.AddModelError(nameof(model.Order), "Bu sıra numarası bu kursta zaten kullanılıyor.");
                    model.CourseTitle = courseTitle;
                    return View(model);
                }

                throw;
            }
            catch
            {
                _fileService.DeleteFile(videoPath);
                throw;
            }

            return RedirectToAction(nameof(CourseDetails), new { id = model.CourseId });
        }

        model.CourseTitle = courseTitle;
        return View(model);
    }

    public async Task<IActionResult> EditLesson(int id)
    {
        var teacherId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(teacherId))
            return RedirectToAction("Login", "Account");

        var lesson = await _context.Lessons
            .AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == id && l.Course.TeacherId == teacherId);

        if (lesson == null) return NotFound();

        var viewModel = new EditLessonViewModel
        {
            Id = lesson.Id,
            CourseId = lesson.CourseId,
            Title = lesson.Title,
            Description = lesson.Description,
            Order = lesson.Order,
            CurrentVideoUrl = lesson.VideoUrl
        };

        return View(viewModel);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditLesson(EditLessonViewModel model)
    {
        var teacherId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(teacherId))
            return RedirectToAction("Login", "Account");

        var lesson = await _context.Lessons
            .FirstOrDefaultAsync(l => l.Id == model.Id && l.CourseId == model.CourseId && l.Course.TeacherId == teacherId);

        if (lesson == null) return NotFound();

        var trimmedTitle = model.Title?.Trim() ?? string.Empty;
        if (trimmedTitle.Length > 200)
            ModelState.AddModelError(nameof(model.Title), "Ders başlığı en fazla 200 karakter olabilir.");

        if (model.Order < 1)
            ModelState.AddModelError(nameof(model.Order), "Ders sırası en az 1 olmalıdır.");

        string? newVideoPath = null;
        var oldVideoUrl = lesson.VideoUrl;

        if (ModelState.IsValid && model.NewVideoFile != null)
        {
            var uploadResult = await _fileService.UploadVideoAsync(model.NewVideoFile);
            if (!uploadResult.IsValid || string.IsNullOrEmpty(uploadResult.FilePath))
            {
                ModelState.AddModelError("NewVideoFile", uploadResult.ErrorMessage ?? "Video yüklenemedi.");
            }
            else if (uploadResult.FilePath.Length > 500)
            {
                _fileService.DeleteFile(uploadResult.FilePath);
                ModelState.AddModelError("NewVideoFile", "Video yolu en fazla 500 karakter olabilir.");
            }
            else
            {
                newVideoPath = uploadResult.FilePath;
            }
        }

        if (ModelState.IsValid)
        {
            var oldOrder = lesson.Order;
            var newOrder = model.Order;

            lesson.Title = trimmedTitle;
            lesson.Description = model.Description?.Trim() ?? string.Empty;

            if (newVideoPath != null)
                lesson.VideoUrl = newVideoPath;

            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                if (newOrder != oldOrder)
                {
                    var conflictingLesson = await _context.Lessons
                        .FirstOrDefaultAsync(l => l.CourseId == lesson.CourseId && l.Order == newOrder && l.Id != lesson.Id);

                    if (conflictingLesson != null)
                    {
                        var maxOrder = await _context.Lessons
                            .Where(l => l.CourseId == lesson.CourseId)
                            .MaxAsync(l => l.Order);

                        // Unique (CourseId, Order) ve Order >= 1 kurallarına uyarak takas
                        lesson.Order = maxOrder + 1;
                        await _context.SaveChangesAsync();

                        conflictingLesson.Order = oldOrder;
                        await _context.SaveChangesAsync();
                    }

                    lesson.Order = newOrder;
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
            }
            catch (DbUpdateException)
            {
                await transaction.RollbackAsync();

                if (!string.IsNullOrEmpty(newVideoPath))
                    _fileService.DeleteFile(newVideoPath);

                var orderExists = await _context.Lessons
                    .AsNoTracking()
                    .AnyAsync(l => l.CourseId == lesson.CourseId && l.Order == newOrder && l.Id != lesson.Id);

                if (orderExists)
                {
                    ModelState.AddModelError(nameof(model.Order), "Bu sıra numarası bu kursta zaten kullanılıyor.");
                    model.CurrentVideoUrl = oldVideoUrl;
                    return View(model);
                }

                throw;
            }
            catch
            {
                await transaction.RollbackAsync();

                if (!string.IsNullOrEmpty(newVideoPath))
                    _fileService.DeleteFile(newVideoPath);

                throw;
            }

            if (newVideoPath != null && !string.IsNullOrEmpty(oldVideoUrl))
                _fileService.DeleteFile(oldVideoUrl);

            return RedirectToAction(nameof(CourseDetails), new { id = lesson.CourseId });
        }

        model.CurrentVideoUrl = oldVideoUrl;
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteLesson(int id, int courseId)
    {
        var teacherId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(teacherId))
            return RedirectToAction("Login", "Account");

        var lesson = await _context.Lessons
            .FirstOrDefaultAsync(l => l.Id == id && l.CourseId == courseId && l.Course.TeacherId == teacherId);

        if (lesson == null) return NotFound();

        var videoUrl = lesson.VideoUrl;

        try
        {
            _context.Lessons.Remove(lesson);
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            TempData["ErrorMessage"] = "Bu derse bağlı kayıtlar bulunduğu için ders silinemez.";
            return RedirectToAction(nameof(CourseDetails), new { id = courseId });
        }

        if (!string.IsNullOrEmpty(videoUrl))
            _fileService.DeleteFile(videoUrl);

        return RedirectToAction(nameof(CourseDetails), new { id = courseId });
    }

    public async Task<IActionResult> CourseDetails(int id)
    {
        var teacherId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(teacherId))
            return RedirectToAction("Login", "Account");

        var course = await _context.Courses
            .AsNoTracking()
            .AsSplitQuery()
            .Include(c => c.Category)
            .Include(c => c.Lessons.OrderBy(l => l.Order))
            .Include(c => c.Enrollments)
            .FirstOrDefaultAsync(c => c.Id == id && c.TeacherId == teacherId);

        if (course == null) return NotFound();

        return View(course);
    }
}
