using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using CoursePlatform.Data;
using CoursePlatform.Models;
using CoursePlatform.ViewModels;

namespace CoursePlatform.Controllers;

[Authorize(Roles = "Student")]
public class StudentController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public StudentController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    // 1. Kayıtlı Kurslar
    public async Task<IActionResult> MyCourses()
    {
        var studentId = _userManager.GetUserId(User);
        if (string.IsNullOrEmpty(studentId))
        {
            return RedirectToPage("/Account/Login", new { area = "Identity" });
        }

        var enrolledCourses = await _context.Enrollments
           .Where(e => e.StudentId == studentId)
          .Include(e => e.Course)
            .ThenInclude(c => c.Teacher)
            .Include(e => e.Course)
           .ThenInclude(c => c.Lessons)
            .Select(e => e.Course)
            .ToListAsync();


        return View(enrolledCourses);
    }

    // 2. Kursa Kayıt Olma
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Enroll(int courseId)
    {
        var studentId = _userManager.GetUserId(User);
        if (string.IsNullOrEmpty(studentId))
        {
            return RedirectToPage("/Account/Login", new { area = "Identity" });
        }

        var courseExists = await _context.Courses.AnyAsync(c => c.Id == courseId);
        if (!courseExists)
        {
            return NotFound();
        }

        var alreadyEnrolled = await _context.Enrollments
            .AnyAsync(e => e.StudentId == studentId && e.CourseId == courseId);

        if (!alreadyEnrolled)
        {
            var enrollment = new Enrollment
            {
                StudentId = studentId,
                CourseId = courseId,
                EnrolledAt = DateTime.UtcNow
            };

            try
            {
                _context.Enrollments.Add(enrollment);
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                var existsNow = await _context.Enrollments
                    .AnyAsync(e => e.StudentId == studentId && e.CourseId == courseId);
                if (!existsNow)
                {
                    throw;
                }
            }
        }

        return RedirectToAction(nameof(MyCourses));
    }

    // 3. Kurs İzleme ve İlerleme Takibi Sayfası
    public async Task<IActionResult> Watch(int courseId, int? lessonId)
    {
        var studentId = _userManager.GetUserId(User);
        if (string.IsNullOrEmpty(studentId))
        {
            return RedirectToPage("/Account/Login", new { area = "Identity" });
        }

        var isEnrolled = await _context.Enrollments
            .AnyAsync(e => e.StudentId == studentId && e.CourseId == courseId);

        if (!isEnrolled)
        {
            return RedirectToAction(nameof(MyCourses));
        }

        var course = await _context.Courses
            .Include(c => c.Teacher)
            .Include(c => c.Lessons.OrderBy(l => l.Order))
            .FirstOrDefaultAsync(c => c.Id == courseId);

        if (course == null || !course.Lessons.Any())
        {
            TempData["ErrorMessage"] = "Bu kursta henüz ders bulunmamaktadır.";
            return RedirectToAction(nameof(MyCourses));
        }

        var currentLesson = (lessonId.HasValue
            ? course.Lessons.FirstOrDefault(l => l.Id == lessonId.Value)
            : null) ?? course.Lessons.First();

        var lessonIds = course.Lessons.Select(l => l.Id).ToList();
        var completedLessonIds = await _context.LessonProgresses
            .Where(lp => lp.StudentId == studentId && lessonIds.Contains(lp.LessonId) && lp.IsCompleted)
            .Select(lp => lp.LessonId)
            .ToListAsync();

        int totalLessons = course.Lessons.Count;
        int completedCount = completedLessonIds.Count;
        int progressPercentage = totalLessons > 0 ? (int)Math.Round((double)completedCount / totalLessons * 100) : 0;

        var viewModel = new CourseWatchViewModel
        {
            Course = course,
            CurrentLesson = currentLesson,
            Lessons = course.Lessons.ToList(),
            CompletedLessonIds = completedLessonIds,
            ProgressPercentage = progressPercentage
        };

        return View(viewModel);
    }

    // 4. Dersi Tamamlandı / Tamamlanmadı Olarak İşaretleme (POST)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleLessonProgress(int lessonId, int courseId)
    {
        var studentId = _userManager.GetUserId(User);
        if (string.IsNullOrEmpty(studentId))
        {
            return RedirectToPage("/Account/Login", new { area = "Identity" });
        }

        var isEnrolled = await _context.Enrollments
            .AnyAsync(e => e.StudentId == studentId && e.CourseId == courseId);

        if (!isEnrolled)
        {
            return RedirectToAction(nameof(MyCourses));
        }

        var lessonExists = await _context.Lessons
            .AnyAsync(l => l.Id == lessonId && l.CourseId == courseId);

        if (!lessonExists)
        {
            return NotFound();
        }

        var progress = await _context.LessonProgresses
            .FirstOrDefaultAsync(lp => lp.StudentId == studentId && lp.LessonId == lessonId);

        bool isNew = false;
        if (progress == null)
        {
            isNew = true;
            progress = new LessonProgress
            {
                StudentId = studentId,
                LessonId = lessonId,
                IsCompleted = true,
                CompletedAt = DateTime.UtcNow
            };
            _context.LessonProgresses.Add(progress);
        }
        else
        {
            progress.IsCompleted = !progress.IsCompleted;
            progress.CompletedAt = progress.IsCompleted ? DateTime.UtcNow : null;
        }

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            var existsNow = await _context.LessonProgresses
                .AnyAsync(lp => lp.StudentId == studentId && lp.LessonId == lessonId);
            if (!isNew || !existsNow)
            {
                throw;
            }
        }

        return RedirectToAction(nameof(Watch), new { courseId, lessonId });
    }
}
