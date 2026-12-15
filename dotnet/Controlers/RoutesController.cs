namespace service.Controllers
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net;
    using System.Threading.Tasks;
    using Microsoft.AspNetCore.Http;
    using Microsoft.AspNetCore.Mvc;
    using Newtonsoft.Json;
    using Vtex.Api.Context;
    using WishList.Data;
    using WishList.Exporting;
    using WishList.Models;
    using WishList.Services;

    public class RoutesController : Controller
    {
        private readonly IIOServiceContext _context;
        private readonly IWishListRepository _wishListRepository;
        private readonly IWishListService _wishListService;

        public RoutesController(IIOServiceContext context, IWishListRepository wishListRepository, IWishListService wishListService)
        {
            this._context = context ?? throw new ArgumentNullException(nameof(context));
            this._wishListRepository = wishListRepository ?? throw new ArgumentNullException(nameof(wishListRepository));
            this._wishListService = wishListService ?? throw new ArgumentNullException(nameof(wishListService));
        }

        public async Task<IActionResult> ExportAllLists()
        {
            HttpStatusCode accessStatus = await _wishListService.EnsureExportAccess();
            if (accessStatus != HttpStatusCode.OK)
            {
                return StatusCode((int)accessStatus);
            }

            try
            {
                WishListsWrapper wishListsWrapper = await _wishListRepository.GetAllLists(HttpContext.RequestAborted);
                return Json(wishListsWrapper);
            }
            catch (WishListExportException exception)
            {
                var error = ExportErrorContract.From(exception);
                if (exception is ExportBusyException)
                {
                    Response.Headers["Retry-After"] = "5";
                }

                return StatusCode(error.StatusCode, new
                {
                    code = error.Code,
                    message = error.Message,
                    retryable = error.Retryable
                });
            }
        }
    }
}
