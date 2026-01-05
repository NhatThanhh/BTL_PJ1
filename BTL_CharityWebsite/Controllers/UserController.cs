using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.Mvc;
using BTL_CharityWebsite.Models;
using BTL_CharityWebsite.ViewModel;
using System.Threading.Tasks;
using System.Data.Entity;
using System.Web.Services.Protocols;
using Newtonsoft.Json;
using System.Net.Http;
using System.Text;
using System.IO;
using System.Diagnostics;

namespace BTL_CharityWebsite.Controllers
{
    public class UserController : Controller
    {
        private readonly CharityManagementEntities db;
        public UserController(CharityManagementEntities db)
        {
            this.db = db;
        }
        public UserController() : this(new CharityManagementEntities()) { }
        // GET: User
        public ActionResult Index()
        {
            return View();
        }
        public ActionResult DangKy()
        {
            return View(new RegisterVM());
        }
        [HttpPost]
        public ActionResult DangKy(RegisterVM nd)
        {
            if (!ModelState.IsValid)
            {
                return View(nd);
            }

            var existingUser = db.NGUOIDUNGs.FirstOrDefault(u => u.TaiKhoan == nd.TaiKhoan);
            if (existingUser != null)
            {
                ModelState.AddModelError("TaiKhoan", "Tài khoản đã tồn tại.");
                return View(nd);
            }

            var existingEmail = db.NGUOIDUNGs.FirstOrDefault(u => u.Email == nd.Email);
            if (existingEmail != null)
            {
                ModelState.AddModelError("Email", "Email đã được sử dụng.");
                return View(nd);
            }

            var user = new NGUOIDUNG()
            {
                HoTen = nd.HoTen,
                TaiKhoan = nd.TaiKhoan,
                MatKhau = nd.MatKhau,
                Email = nd.Email,
                DiaChi = nd.DiaChi,
                SDT = nd.SDT,
                NgaySinh = nd.NgaySinh,
                NgayDangKi = DateTime.Now
            };

            try
            {
                db.NGUOIDUNGs.Add(user);
                db.SaveChanges();

                return RedirectToAction("DangNhap");
            }
            catch (Exception ex)
            {
                ModelState.AddModelError("", "Đã có lỗi xảy ra, vui lòng thử lại.");
                return View(nd);
            }
        }
        public ActionResult DangNhap()
        {
            return View(new RegisterVM());
        }

        [HttpPost]
        public ActionResult Dangnhap(FormCollection collection)
        {
            var tendn = collection["TenDN"];
            var matkhau = collection["MatKhau"];
            if (String.IsNullOrEmpty(tendn))
            {
                ViewData["Loi1"] = "Tên đăng nhập không được để trống";
            }
            else if (String.IsNullOrEmpty(matkhau))
            {
                ViewData["Loi2"] = "Mật khẩu không được để trống";
            }
            // Nếu có lỗi, trả lại View
            if (!ModelState.IsValid)
            {
                return View();
            }

            // Kiểm tra tài khoản và mật khẩu
            var ngd = db.NGUOIDUNGs.SingleOrDefault(n => n.TaiKhoan == tendn && n.MatKhau == matkhau);
            if (ngd != null)
            {
                // Đăng nhập thành công
                Session["TaiKhoan"] = ngd;
                if (TempData["ReturnUrl"] != null)
                {
                    return Redirect(TempData["ReturnUrl"].ToString());
                }
                return RedirectToAction("Index", "Home");
            }

            // Sai tài khoản hoặc mật khẩu
            ViewData["Loi3"] = "Tên đăng nhập hoặc mật khẩu không đúng !";
            return View();
        }

        // Đăng nhập bằng khuôn mặt

        private static readonly HttpClient client = new HttpClient();
        private readonly string apiUrl = "http://127.0.0.1:8000/predict/"; // API của FastAPI

        [HttpGet]
        public ActionResult CheckFaceEmbedding()
        {
            var nguoiDung = Session["TaiKhoan"] as NGUOIDUNG;
            if (nguoiDung == null)
            {
                return Json(new
                {
                    success = false,
                    message = "Chưa đăng nhập"
                }, JsonRequestBehavior.AllowGet);
            }

            using (var db = new CharityManagementEntities())
            {
                bool hasEmbedding = db.NGUOIDUNG_EMB
                    .Any(x => x.MaND == nguoiDung.MaND);

                return Json(new
                {
                    success = true,
                    hasEmbedding = hasEmbedding
                }, JsonRequestBehavior.AllowGet);
            }
        }

        // Xoá embed nguòi dùng nếu đã từng đăng ký
        [HttpPost]
        public ActionResult DeleteFaceEmbedding()
        {
            var user = Session["TaiKhoan"] as NGUOIDUNG;
            if (user == null)
                return Json(new { success = false, message = "Chưa đăng nhập" });

            using (var db = new CharityManagementEntities())
            {
                var embeds = db.NGUOIDUNG_EMB.Where(x => x.MaND == user.MaND);
                db.NGUOIDUNG_EMB.RemoveRange(embeds);
                db.SaveChanges();
            }

            return Json(new { success = true });
        }


        [HttpGet]
        public ActionResult UploadFace()
        {
            return View(); // Trả về view UploadFace.cshtml
        }
        [HttpPost]
        public async Task<ActionResult> UploadFace(IEnumerable<HttpPostedFileBase> file)
        {
            var nguoiDung = Session["TaiKhoan"] as NGUOIDUNG;
            if (file == null || !file.Any())
            {
                return Json(new { success = false, message = "Vui lòng chọn 3 ảnh khuôn mặt" });
            }

            if (file.Count() != 3)
            {
                return Json(new { success = false, message = "Phải upload đúng 3 ảnh" });
            }

            
            if (nguoiDung == null)
            {
                return Json(new { success = false, message = "Chưa đăng nhập" });
            }

            int savedCount = 0;

            try
            {
                foreach (var f in file)
                {
                    if (f == null || f.ContentLength == 0)
                        continue;

                    // =====================================
                    // 1️⃣ ĐỌC FILE 1 LẦN DUY NHẤT
                    // =====================================
                    byte[] imageBytes;
                    using (var ms = new MemoryStream())
                    {
                        f.InputStream.CopyTo(ms);
                        imageBytes = ms.ToArray();
                    }

                    if (imageBytes.Length == 0)
                        continue;

                    // =====================================
                    // 2️⃣ CHECK TRÙNG KHUÔN MẶT (FACE-LOGIN)
                    // =====================================
                    using (var checkContent = new MultipartFormDataContent())
                    {
                        var checkImage = new ByteArrayContent(imageBytes);
                        checkImage.Headers.ContentType =
                            new System.Net.Http.Headers.MediaTypeHeaderValue("image/jpeg");

                        checkContent.Add(checkImage, "file", f.FileName);

                        var checkResponse = await client.PostAsync(
                            "http://127.0.0.1:8001/face-login",
                            checkContent
                        );

                        if (checkResponse.IsSuccessStatusCode)
                        {
                            var checkJson = await checkResponse.Content.ReadAsStringAsync();
                            var loginResult = JsonConvert.DeserializeObject<FaceLoginResponse>(checkJson);

                            // ⚠️ Trùng khuôn mặt với user khác
                            if (loginResult != null &&
                                loginResult.success &&
                                loginResult.MaND != nguoiDung.MaND)
                            {
                                return Json(new
                                {
                                    success = false,
                                    message = "Khuôn mặt này đã được đăng ký cho tài khoản khác"
                                });
                            }
                        }
                    }

                    // =====================================
                    // 3️⃣ TRÍCH EMBEDDING & LƯU (GIỮ NGUYÊN LOGIC)
                    // =====================================
                    using (var embedContent = new MultipartFormDataContent())
                    {
                        var imageContent = new ByteArrayContent(imageBytes);
                        imageContent.Headers.ContentType =
                            new System.Net.Http.Headers.MediaTypeHeaderValue("image/jpeg");

                        embedContent.Add(imageContent, "file", f.FileName);

                        var response = await client.PostAsync(apiUrl, embedContent);
                        if (!response.IsSuccessStatusCode)
                            continue;

                        var json = await response.Content.ReadAsStringAsync();
                        var apiResult = JsonConvert.DeserializeObject<FaceEmbeddingResponse>(json);

                        if (apiResult?.embedding == null)
                            continue;

                        System.Diagnostics.Debug.WriteLine(
                            $"Embedding length: {apiResult.embedding.Length}");

                        // ✅ GIỮ NGUYÊN CÁCH LƯU
                        SaveEmbeddingToDatabase(nguoiDung.MaND, apiResult.embedding);
                        savedCount++;
                    }
                }

                if (savedCount == 0)
                {
                    return Json(new
                    {
                        success = false,
                        message = "Không nhận diện được khuôn mặt từ ảnh"
                    });
                }

                return Json(new
                {
                    success = true,
                    message = $"Đã lưu thành công {savedCount} embedding"
                });
            }
            catch (Exception ex)
            {
                return Json(new
                {
                    success = false,
                    message = ex.Message
                });
            }
        }



        //[HttpPost]
        //public async Task<ActionResult> UploadFace(IEnumerable<HttpPostedFileBase> file)
        //{
        //    if (file == null || !file.Any())
        //    {
        //        return Json(new { success = false, message = "Vui lòng chọn 3 ảnh khuôn mặt" });
        //    }

        //    if (file.Count() != 3)
        //    {
        //        return Json(new { success = false, message = "Phải upload đúng 3 ảnh" });
        //    }

        //    var nguoiDung = Session["TaiKhoan"] as NGUOIDUNG;
        //    if (nguoiDung == null)
        //    {
        //        return Json(new { success = false, message = "Chưa đăng nhập" });
        //    }

        //    int savedCount = 0;

        //    try
        //    {
        //        foreach (var f in file)
        //        {
        //            if (f == null || f.ContentLength == 0)
        //                continue;

        //            using (var content = new MultipartFormDataContent())
        //            {
        //                // reset stream
        //                f.InputStream.Position = 0;

        //                var imageContent = new StreamContent(f.InputStream);
        //                imageContent.Headers.ContentType =
        //                    new System.Net.Http.Headers.MediaTypeHeaderValue("image/jpeg");

        //                content.Add(imageContent, "file", f.FileName);

        //                // gọi API embedding
        //                var response = await client.PostAsync(apiUrl, content);

        //                if (!response.IsSuccessStatusCode)
        //                    continue;

        //                var json = await response.Content.ReadAsStringAsync();
        //                var apiResult = JsonConvert.DeserializeObject<FaceEmbeddingResponse>(json);

        //                if (apiResult?.embedding == null)
        //                    continue;

        //                // LOG
        //                System.Diagnostics.Debug.WriteLine(
        //                    $"Embedding length: {apiResult.embedding.Length}");

        //                // lưu MỖI ẢNH 1 EMBEDDING
        //                SaveEmbeddingToDatabase(nguoiDung.MaND, apiResult.embedding);
        //                savedCount++;
        //            }
        //        }

        //        if (savedCount == 0)
        //        {
        //            return Json(new
        //            {
        //                success = false,
        //                message = "Không nhận diện được khuôn mặt từ ảnh"
        //            });
        //        }

        //        return Json(new
        //        {
        //            success = true,
        //            message = $"Đã lưu thành công {savedCount} embedding"
        //        });
        //    }
        //    catch (Exception ex)
        //    {
        //        return Json(new
        //        {
        //            success = false,
        //            message = ex.Message
        //        });
        //    }
        //}

        private void SaveEmbeddingToDatabase(int maND, float[] embedding)
        {
            using (var db = new CharityManagementEntities())
            {
                // Convert float[] → byte[]
                byte[] embeddingBytes = new byte[embedding.Length * sizeof(float)];
                Buffer.BlockCopy(embedding, 0, embeddingBytes, 0, embeddingBytes.Length);

                // Log kiểm tra
                System.Diagnostics.Debug.WriteLine(
                    $"Saving embedding: {embedding.Length} floats = {embeddingBytes.Length} bytes");

                var userEmbedding = new NGUOIDUNG_EMB
                {
                    MaND = maND,
                    Embedding = embeddingBytes,   // VARBINARY(MAX)
                    CreatedDate = DateTime.Now
                };

                db.NGUOIDUNG_EMB.Add(userEmbedding);
                db.SaveChanges();
            }
        }

        // Đăng nhập bằng khuôn mặt
        [HttpGet]
        public ActionResult Face_login()
        {
            return View();
        }

        [HttpPost]
        public async Task<ActionResult> Face_login(HttpPostedFileBase file)
        {
            if (file == null || file.ContentLength == 0)
            {
                return Json(new
                {
                    success = false,
                    message = "Vui lòng chụp ảnh khuôn mặt"
                });
            }

            try
            {
                using (var content = new MultipartFormDataContent())
                {
                    // ⚠️ reset stream
                    file.InputStream.Position = 0;

                    var imageContent = new StreamContent(file.InputStream);
                    imageContent.Headers.ContentType =
                        new System.Net.Http.Headers.MediaTypeHeaderValue("image/jpeg");

                    // PHẢI là "file"
                    content.Add(imageContent, "file", file.FileName);

                    // 🔗 gọi API face-login
                    var response = await client.PostAsync("http://127.0.0.1:8001/face-login", content);

                    if (!response.IsSuccessStatusCode)
                    {
                        return Json(new
                        {
                            success = false,
                            message = "Không thể kết nối Face API"
                        });
                    }

                    var json = await response.Content.ReadAsStringAsync();
                    var apiResult = JsonConvert.DeserializeObject<FaceLoginResponse>(json);

                    if (apiResult == null || !apiResult.success)
                    {
                        return Json(new
                        {
                            success = false,
                            message = apiResult?.message ?? "Đăng nhập thất bại"
                        });
                    }

                    // ✅ LẤY USER TỪ DATABASE
                    using (var db = new CharityManagementEntities())
                    {
                        var user = db.NGUOIDUNGs.FirstOrDefault(x => x.MaND == apiResult.MaND);
                        if (user == null)
                        {
                            return Json(new
                            {
                                success = false,
                                message = "Người dùng không tồn tại"
                            });
                        }

                        // ✅ SET SESSION ĐĂNG NHẬP
                        Session["TaiKhoan"] = user;

                        return Json(new
                        {
                            success = true,
                            message = "Đăng nhập bằng khuôn mặt thành công",
                            redirectUrl = Url.Action("Index", "Home"),
                            distance = apiResult.distance
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                return Json(new
                {
                    success = false,
                    message = ex.Message
                });
            }
        }

        //Lấy thông tin người dùng
        public ActionResult ThongTinNguoiDung()
        {
            var user = (NGUOIDUNG)Session["TaiKhoan"];
            if (user == null)
            {
                return RedirectToAction("DangNhap");
            }
            return View(user);
        }


        //Chỉnh sửa thông tin
        [HttpGet]
        public ActionResult ChinhSuaThongTin()
        {
            if (Session["TaiKhoan"] == null || string.IsNullOrEmpty(Session["TaiKhoan"].ToString()))
            {
                return RedirectToAction("DangNhap", "User");
            }

            NGUOIDUNG currentUser = (NGUOIDUNG)Session["TaiKhoan"];
            return View(currentUser); // Truyền thông tin người dùng hiện tại vào View
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult ChinhSuaThongTin(NGUOIDUNG user)
        {
            if (Session["TaiKhoan"] == null || string.IsNullOrEmpty(Session["TaiKhoan"].ToString()))
            {
                return RedirectToAction("DangNhap", "User");
            }

            // Lấy thông tin người dùng hiện tại từ Session
            NGUOIDUNG currentUser = (NGUOIDUNG)Session["TaiKhoan"];

            // Tìm người dùng từ cơ sở dữ liệu theo ID
            var userInDb = db.NGUOIDUNGs.SingleOrDefault(u => u.MaND == currentUser.MaND);
            if (userInDb != null)
            {
                var existingUser = db.NGUOIDUNGs.FirstOrDefault(u => u.Email == user.Email);
                if (existingUser != null && existingUser.MaND != userInDb.MaND)
                {
                    if (existingUser.Email == user.Email)
                        ModelState.AddModelError("Email", "Email đã được sử dụng.");
                    return View(userInDb);
                }
                // Cập nhật thông tin từ ViewModel (người dùng chỉ được chỉnh sửa các trường cần thiết)
                userInDb.HoTen = user.HoTen;
                userInDb.Email = user.Email;
                userInDb.SDT = user.SDT;
                userInDb.DiaChi = user.DiaChi;
                
                // Lưu thay đổi vào cơ sở dữ liệu
                db.SaveChanges();

                // Cập nhật Session với thông tin mới
                Session["TaiKhoan"] = userInDb;
                
                TempData["TBThanhCong"] = "Cập nhật thông tin thành công!";
                return RedirectToAction("ThongTinNguoiDung", "User");
            }
            else
            {
                TempData["TBLoi"] = "Không tìm thấy người dùng!";
                return RedirectToAction("DangNhap", "User");
            }
        }
        [HttpGet]
        public ActionResult DoiMatKhau()
        {
            if (Session["TaiKhoan"] == null || string.IsNullOrEmpty(Session["TaiKhoan"].ToString()))
            {
                return RedirectToAction("DangNhap", "User");
            }

            return View();
        }

        //Đổi mật khẩu
        [HttpPost]
        public ActionResult DoiMatKhau(FormCollection c)
        {
            if (Session["TaiKhoan"] == null || string.IsNullOrEmpty(Session["TaiKhoan"].ToString()))
            {
                return RedirectToAction("DangNhap", "User");
            }
            NGUOIDUNG currentUser = (NGUOIDUNG)Session["TaiKhoan"];
            var userDb = db.NGUOIDUNGs.SingleOrDefault(u => u.MaND == currentUser.MaND);
            
            if(userDb == null)
            {
               
                return RedirectToAction("DangNhap", "User");
            }
            string _MatKhauCu = Request.Form["MatKhauCu"];
            string _MatKhauMoi = Request.Form["MatKhauMoi"];

            if(userDb.MatKhau != _MatKhauCu)
            {
                ViewBag.Loi1 = "Mật khẩu hiện tại không chính xác";
                return View();
            }

            if (string.IsNullOrEmpty(_MatKhauMoi))
            {
                ViewBag.Loi2 = "Vui lòng nhập mật khẩu mới";
                return View();
            }

            if (_MatKhauCu == _MatKhauMoi)
            {
                ViewBag.Loi2 = "Mật khẩu mới không được trùng với mật khẩu hiện tại";
                return View();
            }

            if (userDb != null)
            {
                userDb.MatKhau = _MatKhauMoi;

                // Lưu thay đổi vào cơ sở dữ liệu
                db.SaveChanges();

                // Cập nhật Session với thông tin mới
                Session["TaiKhoan"] = userDb;

                TempData["SuccessMessage"] = "Đổi mật khẩu thành công!";
                return RedirectToAction("ChinhSuaThongTin");
            }

            return RedirectToAction("ChinhSuaThongTin");
        }
        [HttpGet]
        public ActionResult QuenMatKhau() { return View(); }
        //Quên mật khẩu
        [HttpPost]
        public ActionResult QuenMatKhau(string key)
        {
            var user = db.NGUOIDUNGs.FirstOrDefault(u => u.TaiKhoan == key || u.Email == key);
            if(user != null)
            {
                ViewBag.ThongBao = $"Mật khẩu tài khoản {user.TaiKhoan}  là: {user.MatKhau}";
            }
            else
            {
                ViewBag.ThongBao = "Tài khoản không tồn tại";
            }
            return View();
        }

        //Đăng xuất
        public ActionResult DangXuat()
        {
            Session["TaiKhoan"] = null;
            return RedirectToAction("DangNhap");
        }
        public ActionResult LichSuQuyenGop()
        {
            NGUOIDUNG user = (NGUOIDUNG)Session["TaiKhoan"];
            int id = user.MaND;
            var chiTietQuyenGopData = db.CHITIETQUYENGOPs
                .Join(db.QUYENGOPs, ctqg => ctqg.MaQG, qg => qg.MaQG, (ctqg, qg) => new { ctqg, qg })
                .Where(x => x.qg.MaND == id)
                .Join(db.CHIENDICHes, combined => combined.ctqg.MaCD, cd => cd.MaCD, (combined, cd) => new { combined, cd })
                .Select(x => new ChiTietQuyenGopVM
                {
                    MaQG = x.combined.qg.MaQG,
                    HoTenNguoiDung = db.NGUOIDUNGs.Where(nd => nd.MaND == id).Select(nd => nd.HoTen).FirstOrDefault(),
                    TenChienDich = x.cd.TenCD,
                    SoTienQuyenGop = (decimal)x.combined.ctqg.SoTienQG,
                    NgayQuyenGop = x.combined.qg.NgayQuyenGop.Value
                }).OrderByDescending(x => x.NgayQuyenGop).ToList();
            ViewBag.ChiTietQuyenGop = chiTietQuyenGopData;
            return View();
        }
    }
}