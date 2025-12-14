using System.Web.Mvc;
using System.Web.Routing;
using System.Web;

namespace Project_LTW.Areas.Admin.Controllers
{
    // CheckStaffAttribute - Cho phép cả Admin và Staff
    public class CheckStaffAttribute : ActionFilterAttribute
    {
        public override void OnActionExecuting(ActionExecutingContext filterContext)
        {
            // Kiểm tra xem user có phải Admin hoặc Staff không
            var adminUser = HttpContext.Current.Session["AdminUser"];

            if (adminUser == null)
            {
                // Chưa đăng nhập -> chuyển về trang login
                filterContext.Result = new RedirectToRouteResult(
                    new RouteValueDictionary(new { controller = "Login", action = "Index", Area = "Admin" })
                );
            }

            base.OnActionExecuting(filterContext);
        }
    }
}