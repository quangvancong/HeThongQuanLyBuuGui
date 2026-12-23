(() => {
  const TOKEN_KEY = "buugui_jwt";
  const USER_KEY = "buugui_user";

  const state = {
    token: sessionStorage.getItem(TOKEN_KEY) || "",
    user: JSON.parse(sessionStorage.getItem(USER_KEY) || "null"),
    activeTab: "track",
    statuses: [],
    statusMap: {},
    shipmentPage: 1,
    notifPage: 1,
    currentDetail: null
  };

  const tabMeta = {
    track: ["Tra cứu vận đơn công khai", "Nhập mã vận đơn để xem trạng thái và hành trình chi tiết theo thời gian thực."],
    dashboard: ["Tổng quan hệ thống", "Thống kê số lượng bưu gửi, trạng thái giao nhận và doanh thu cước phí."],
    shipments: ["Quản lý bưu gửi", "Tạo mới, tìm kiếm, chỉnh sửa và cập nhật hành trình vận chuyển."],
    notifications: ["Nhật ký thông báo", "Lịch sử thông báo gửi qua dịch vụ ThongBao.Api."],
    users: ["Quản lý người dùng", "Tạo tài khoản nhân viên/quản trị và kiểm soát trạng thái hoạt động."]
  };

  const $ = (id) => document.getElementById(id);
  const esc = (str) => String(str ?? "").replace(/[&<>"']/g, (m) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", "\"": "&quot;", "'": "&#39;" }[m]));
  const fmtMoney = (v) => `${Number(v || 0).toLocaleString("vi-VN")} ₫`;
  const fmtDate = (iso) => iso ? new Date(iso).toLocaleString("vi-VN") : "—";

  function toast(message, type = "info") {
    const el = document.createElement("div");
    el.className = `toast ${type}`;
    el.textContent = message;
    $("toast-container").appendChild(el);
    setTimeout(() => el.remove(), 3800);
  }

  async function api(path, options = {}) {
    const headers = { ...(options.headers || {}) };
    if (options.body && !headers["Content-Type"]) {
      headers["Content-Type"] = "application/json";
    }
    if (state.token) {
      headers["Authorization"] = `Bearer ${state.token}`;
    }

    const res = await fetch(path, { ...options, headers });
    if (res.status === 401 && state.token && !path.includes("/auth/login")) {
      logout(false);
      toast("Phiên đăng nhập đã hết hạn, vui lòng đăng nhập lại.", "error");
      openModal("modal-login");
      throw new Error("Unauthorized");
    }

    if (res.status === 204) return null;

    const text = await res.text();
    let data = null;
    try { data = text ? JSON.parse(text) : null; } catch { data = text; }

    if (!res.ok) {
      const msg = data?.title || (data?.errors ? Object.values(data.errors).flat().join(" ") : null) || `Lỗi yêu cầu (${res.status})`;
      throw new Error(msg);
    }
    return data;
  }

  function openModal(id) { $(id).classList.remove("hidden"); }
  function closeModal(id) { $(id).classList.add("hidden"); }

  function calcFeeLocal(weight, express) {
    const w = Number(weight || 0);
    if (w <= 0) return 0;
    const base = express ? 35000 : 20000;
    if (w <= 1) return base;
    return base + Math.ceil((w - 1) / 0.5) * (express ? 10000 : 6000);
  }

  function renderAuthState() {
    const loggedIn = Boolean(state.token && state.user);
    const isAdmin = loggedIn && state.user.role === "Admin";

    document.querySelectorAll(".auth-only").forEach((el) => el.classList.toggle("hidden", !loggedIn));
    document.querySelectorAll(".admin-only").forEach((el) => el.classList.toggle("hidden", !isAdmin));

    $("user-card").classList.toggle("hidden", !loggedIn);
    $("btn-open-login").classList.toggle("hidden", loggedIn);

    if (loggedIn) {
      $("user-fullname").textContent = state.user.fullName;
      $("user-role-badge").textContent = `${state.user.username} • ${state.user.role}`;
    } else if (state.activeTab !== "track") {
      switchTab("track");
    }
  }

  function switchTab(tab) {
    state.activeTab = tab;
    document.querySelectorAll(".nav-item").forEach((btn) => btn.classList.toggle("active", btn.dataset.tab === tab));
    document.querySelectorAll(".tab-panel").forEach((p) => p.classList.toggle("hidden", p.id !== `tab-${tab}`));
    const [title, sub] = tabMeta[tab] || ["", ""];
    $("page-title").textContent = title;
    $("page-subtitle").textContent = sub;

    if (tab === "dashboard") loadDashboard();
    if (tab === "shipments") loadShipments(state.shipmentPage);
    if (tab === "notifications") loadNotifications(state.notifPage);
    if (tab === "users") loadUsers();
  }

  function logout(showToast = true) {
    state.token = "";
    state.user = null;
    sessionStorage.removeItem(TOKEN_KEY);
    sessionStorage.removeItem(USER_KEY);
    renderAuthState();
    if (showToast) toast("Đã đăng xuất.");
  }

  async function loadStatuses() {
    try {
      const list = await api("/api/shipments/statuses");
      state.statuses = list;
      state.statusMap = {};
      const sel = $("filter-status");
      sel.innerHTML = `<option value="">Tất cả trạng thái</option>`;
      for (const s of list) {
        state.statusMap[s.code] = s;
        sel.insertAdjacentHTML("beforeend", `<option value="${esc(s.code)}">${esc(s.displayName)}</option>`);
      }
    } catch (err) {
      console.warn("Could not load statuses", err);
    }
  }

  function renderShipmentDetailHtml(d, allowManage = false) {
    const eventsHtml = (d.events || []).map((e) => `
      <div class="timeline-item">
        <div>
          <span class="badge badge-${esc(e.status)}">${esc(e.statusDisplay)}</span>
          <strong> ${esc(e.location)}</strong>
        </div>
        <div class="timeline-desc">${esc(e.description)}</div>
        <div class="timeline-time">${fmtDate(e.timestamp)}${e.createdBy ? ` • bởi ${esc(e.createdBy)}` : ""}</div>
      </div>
    `).join("");

    let updateBox = "";
    if (allowManage && !d.isTerminal) {
      const nextOptions = [d.status, ...(d.allowedNextStatuses || [])]
        .filter((v, i, a) => a.indexOf(v) === i)
        .map((code) => `<option value="${esc(code)}">${esc(state.statusMap[code]?.displayName || code)}</option>`)
        .join("");

      updateBox = `
        <div class="event-update-box">
          <h4>Cập nhật trạng thái / hành trình</h4>
          <form id="event-form" class="form-grid">
            <div class="form-group">
              <label for="ev-status">Trạng thái mới</label>
              <select id="ev-status" required>${nextOptions}</select>
            </div>
            <div class="form-group">
              <label for="ev-location">Vị trí / Bưu cục *</label>
              <input type="text" id="ev-location" required maxlength="300" placeholder="VD: Bưu cục Cầu Giấy, HN" />
            </div>
            <div class="form-group span-2">
              <label for="ev-desc">Mô tả *</label>
              <input type="text" id="ev-desc" required maxlength="1000" placeholder="VD: Đã xuất kho, đang chuyển tới trung tâm TP.HCM" />
            </div>
            <div class="span-2">
              <button type="submit" class="btn btn-primary">Lưu cập nhật hành trình</button>
            </div>
          </form>
        </div>
      `;
    }

    return `
      <div class="detail-grid">
        <div class="info-box">
          <h4>Mã vận đơn &amp; trạng thái</h4>
          <div class="mono" style="font-size:18px;margin-bottom:6px;">${esc(d.trackingCode)}</div>
          <span class="badge badge-${esc(d.status)}">${esc(d.statusDisplay)}</span>
          <span class="badge ${d.isExpress ? "badge-express" : "badge-standard"}">${d.isExpress ? "Hỏa tốc" : "Tiêu chuẩn"}</span>
          <div class="muted" style="margin-top:8px;">Khối lượng: <strong>${d.weightKg} kg</strong> • Cước phí: <strong>${fmtMoney(d.shippingFee)}</strong></div>
          ${d.note ? `<div class="muted" style="margin-top:4px;">Ghi chú: ${esc(d.note)}</div>` : ""}
        </div>
        <div class="info-box">
          <h4>Mốc thời gian</h4>
          <div>Tạo đơn: <strong>${fmtDate(d.createdAt)}</strong></div>
          <div>Cập nhật: <strong>${fmtDate(d.updatedAt)}</strong></div>
          <div>Giao thành công: <strong>${fmtDate(d.deliveredAt)}</strong></div>
        </div>
        <div class="info-box">
          <h4>Người gửi</h4>
          <div><strong>${esc(d.senderName)}</strong> (${esc(d.senderPhone)})</div>
          <div class="muted">${esc(d.originAddress)}</div>
        </div>
        <div class="info-box">
          <h4>Người nhận</h4>
          <div><strong>${esc(d.receiverName)}</strong> (${esc(d.receiverPhone)})</div>
          <div class="muted">${esc(d.destinationAddress)}</div>
        </div>
      </div>
      <h4>Hành trình bưu gửi</h4>
      <div class="timeline">${eventsHtml || '<div class="muted">Chưa có sự kiện nào.</div>'}</div>
      ${updateBox}
    `;
  }

  async function handleTrack(e) {
    e.preventDefault();
    const code = $("track-input").value.trim().toUpperCase();
    if (!code) return;

    const container = $("track-result");
    try {
      const detail = await api(`/api/shipments/track/${encodeURIComponent(code)}`);
      container.className = "card";
      container.innerHTML = renderShipmentDetailHtml(detail, false);
    } catch (err) {
      container.className = "card";
      container.innerHTML = `<div class="muted">${esc(err.message)}</div>`;
    }
  }

  async function loadDashboard() {
    try {
      const stats = await api("/api/shipments/stats");
      $("kpi-grid").innerHTML = `
        <div class="kpi-card accent-blue"><div class="kpi-label">Tổng bưu gửi</div><div class="kpi-value">${stats.totalShipments}</div></div>
        <div class="kpi-card accent-amber"><div class="kpi-label">Đang xử lý / vận chuyển</div><div class="kpi-value">${stats.activeShipments}</div></div>
        <div class="kpi-card accent-green"><div class="kpi-label">Giao thành công</div><div class="kpi-value">${stats.deliveredShipments}</div></div>
        <div class="kpi-card accent-red"><div class="kpi-label">Thất bại / Hoàn</div><div class="kpi-value">${stats.failedOrReturnedShipments}</div></div>
        <div class="kpi-card"><div class="kpi-label">Đã hủy</div><div class="kpi-value">${stats.cancelledShipments}</div></div>
        <div class="kpi-card accent-blue"><div class="kpi-label">Tổng doanh thu cước</div><div class="kpi-value" style="font-size:21px;">${fmtMoney(stats.totalShippingRevenue)}</div></div>
      `;

      const maxVal = Math.max(1, ...Object.values(stats.byStatus || {}));
      $("status-bars").innerHTML = state.statuses.map((s) => {
        const count = stats.byStatus?.[s.code] ?? 0;
        const pct = Math.round((count / maxVal) * 100);
        return `
          <div class="status-bar-row">
            <div><span class="badge badge-${esc(s.code)}">${esc(s.displayName)}</span></div>
            <div class="bar-track"><div class="bar-fill" style="width:${pct}%"></div></div>
            <div class="text-right"><strong>${count}</strong></div>
          </div>
        `;
      }).join("");
    } catch (err) {
      toast(err.message, "error");
    }
  }

  async function loadShipments(page = 1) {
    state.shipmentPage = page;
    const params = new URLSearchParams({ page: String(page), pageSize: "12" });
    const search = $("filter-search").value.trim();
    const status = $("filter-status").value;
    const express = $("filter-express").value;
    const from = $("filter-from").value;
    const to = $("filter-to").value;

    if (search) params.set("search", search);
    if (status) params.set("status", status);
    if (express) params.set("isExpress", express);
    if (from) params.set("fromDate", from);
    if (to) params.set("toDate", to);

    try {
      const data = await api(`/api/shipments?${params.toString()}`);
      const tbody = $("shipments-tbody");
      if (!data.items.length) {
        tbody.innerHTML = `<tr><td colspan="8" class="muted" style="text-align:center;padding:24px;">Không có bưu gửi nào phù hợp.</td></tr>`;
      } else {
        const isAdmin = state.user?.role === "Admin";
        tbody.innerHTML = data.items.map((s) => `
          <tr>
            <td class="mono">${esc(s.trackingCode)}</td>
            <td><strong>${esc(s.senderName)}</strong><div class="muted">${esc(s.senderPhone)}</div></td>
            <td><strong>${esc(s.receiverName)}</strong><div class="muted">${esc(s.receiverPhone)}</div></td>
            <td><span class="badge ${s.isExpress ? "badge-express" : "badge-standard"}">${s.isExpress ? "Hỏa tốc" : "Tiêu chuẩn"}</span></td>
            <td>${s.weightKg} kg<div class="muted">${fmtMoney(s.shippingFee)}</div></td>
            <td><span class="badge badge-${esc(s.status)}">${esc(s.statusDisplay)}</span></td>
            <td class="muted">${fmtDate(s.createdAt)}</td>
            <td>
              <div class="row-actions">
                <button class="btn btn-sm btn-secondary" data-action="detail" data-code="${esc(s.trackingCode)}">Chi tiết</button>
                <button class="btn btn-sm btn-secondary" data-action="edit" data-code="${esc(s.trackingCode)}">Sửa</button>
                ${isAdmin ? `<button class="btn btn-sm btn-danger" data-action="delete" data-code="${esc(s.trackingCode)}">Xóa</button>` : ""}
              </div>
            </td>
          </tr>
        `).join("");
      }

      renderPagination("shipments-pagination", data, (p) => loadShipments(p));
    } catch (err) {
      toast(err.message, "error");
    }
  }

  function renderPagination(elId, data, onPage) {
    const el = $(elId);
    el.innerHTML = `
      <div>Tổng <strong>${data.totalCount}</strong> bản ghi • Trang ${data.page}/${Math.max(1, data.totalPages)}</div>
      <div class="pagination-btns">
        <button class="btn btn-sm btn-secondary" ${data.page <= 1 ? "disabled" : ""} id="${elId}-prev">Trước</button>
        <button class="btn btn-sm btn-secondary" ${data.page >= data.totalPages ? "disabled" : ""} id="${elId}-next">Sau</button>
      </div>
    `;
    const prev = $(`${elId}-prev`);
    const next = $(`${elId}-next`);
    if (prev && data.page > 1) prev.onclick = () => onPage(data.page - 1);
    if (next && data.page < data.totalPages) next.onclick = () => onPage(data.page + 1);
  }

  async function openDetailModal(code) {
    try {
      const detail = await api(`/api/shipments/${encodeURIComponent(code)}`);
      state.currentDetail = detail;
      $("detail-modal-title").textContent = `Bưu gửi ${detail.trackingCode}`;
      $("detail-modal-body").innerHTML = renderShipmentDetailHtml(detail, true);
      openModal("modal-detail");

      const eventForm = $("event-form");
      if (eventForm) {
        eventForm.onsubmit = async (e) => {
          e.preventDefault();
          try {
            const updated = await api(`/api/shipments/${encodeURIComponent(code)}/events`, {
              method: "POST",
              body: JSON.stringify({
                status: $("ev-status").value,
                location: $("ev-location").value.trim(),
                description: $("ev-desc").value.trim()
              })
            });
            toast("Đã cập nhật hành trình bưu gửi.", "success");
            await openDetailModal(updated.trackingCode);
            loadShipments(state.shipmentPage);
          } catch (err) {
            toast(err.message, "error");
          }
        };
      }
    } catch (err) {
      toast(err.message, "error");
    }
  }

  async function openEditModal(code) {
    try {
      const d = await api(`/api/shipments/${encodeURIComponent(code)}`);
      $("sh-editing-code").value = d.trackingCode;
      $("shipment-modal-title").textContent = `Chỉnh sửa bưu gửi ${d.trackingCode}`;
      $("sh-sender-name").value = d.senderName;
      $("sh-sender-phone").value = d.senderPhone;
      $("sh-origin").value = d.originAddress;
      $("sh-receiver-name").value = d.receiverName;
      $("sh-receiver-phone").value = d.receiverPhone;
      $("sh-destination").value = d.destinationAddress;
      $("sh-weight").value = d.weightKg;
      $("sh-express").checked = d.isExpress;
      $("sh-note").value = d.note || "";
      updateShipmentFeePreview();
      openModal("modal-shipment");
    } catch (err) {
      toast(err.message, "error");
    }
  }

  function openCreateModal() {
    $("shipment-form").reset();
    $("sh-editing-code").value = "";
    $("sh-weight").value = "1.0";
    $("shipment-modal-title").textContent = "Tạo bưu gửi mới";
    updateShipmentFeePreview();
    openModal("modal-shipment");
  }

  function updateShipmentFeePreview() {
    const fee = calcFeeLocal($("sh-weight").value, $("sh-express").checked);
    $("sh-fee-preview").textContent = `Cước dự kiến: ${fmtMoney(fee)}`;
  }

  async function loadNotifications(page = 1) {
    state.notifPage = page;
    const code = $("notif-filter-code").value.trim();
    const params = new URLSearchParams({ page: String(page), pageSize: "15" });
    if (code) params.set("trackingCode", code);

    try {
      const data = await api(`/api/notifications?${params.toString()}`);
      const tbody = $("notifications-tbody");
      if (!data.items.length) {
        tbody.innerHTML = `<tr><td colspan="6" class="muted" style="text-align:center;padding:24px;">Chưa có thông báo nào.</td></tr>`;
      } else {
        tbody.innerHTML = data.items.map((n) => `
          <tr>
            <td class="muted">${fmtDate(n.createdAt)}</td>
            <td class="mono">${esc(n.trackingCode)}</td>
            <td><strong>${esc(n.recipientName)}</strong><div class="muted">${esc(n.recipientPhone)}</div></td>
            <td><span class="badge badge-${esc(n.status)}">${esc(n.statusDisplay)}</span></td>
            <td>${esc(n.message)}</td>
            <td><span class="badge badge-standard">${esc(n.channel)} / ${esc(n.deliveryState)}</span></td>
          </tr>
        `).join("");
      }
      renderPagination("notifications-pagination", data, (p) => loadNotifications(p));
    } catch (err) {
      $("notifications-tbody").innerHTML = `<tr><td colspan="6" class="muted" style="text-align:center;padding:24px;">${esc(err.message)}</td></tr>`;
    }
  }

  async function loadUsers() {
    try {
      const users = await api("/api/users");
      $("users-tbody").innerHTML = users.map((u) => `
        <tr>
          <td class="mono">${esc(u.username)}</td>
          <td>${esc(u.fullName)}</td>
          <td>${esc(u.email)}</td>
          <td><span class="badge badge-standard">${esc(u.role)}</span></td>
          <td><span class="badge ${u.isActive ? "badge-Delivered" : "badge-Cancelled"}">${u.isActive ? "Hoạt động" : "Đã khóa"}</span></td>
          <td class="text-right">
            <button class="btn btn-sm ${u.isActive ? "btn-danger" : "btn-secondary"}" data-user-id="${u.id}" data-active="${!u.isActive}">
              ${u.isActive ? "Khóa" : "Mở khóa"}
            </button>
          </td>
        </tr>
      `).join("");
    } catch (err) {
      toast(err.message, "error");
    }
  }

  // Event bindings
  document.querySelectorAll(".nav-item").forEach((btn) => {
    btn.onclick = () => switchTab(btn.dataset.tab);
  });

  document.querySelectorAll("[data-close]").forEach((btn) => {
    btn.onclick = () => closeModal(btn.dataset.close);
  });

  $("btn-open-login").onclick = () => openModal("modal-login");
  $("btn-open-pw").onclick = () => { $("password-form").reset(); openModal("modal-password"); };
  $("btn-logout").onclick = () => logout(true);
  $("btn-new-shipment").onclick = openCreateModal;
  $("btn-new-user").onclick = () => { $("user-form").reset(); openModal("modal-user"); };
  $("btn-print-waybill").onclick = () => window.print();
  $("btn-refresh-current").onclick = () => switchTab(state.activeTab);

  $("track-form").onsubmit = handleTrack;

  $("fee-form").onsubmit = async (e) => {
    e.preventDefault();
    const w = $("fee-weight").value;
    const ex = $("fee-express").checked;
    try {
      const res = await api(`/api/shipments/estimate-fee?weightKg=${encodeURIComponent(w)}&isExpress=${ex}`);
      $("fee-output").innerHTML = `Cước tạm tính: <strong>${fmtMoney(res.shippingFee)}</strong>`;
    } catch (err) {
      toast(err.message, "error");
    }
  };

  $("sh-weight").oninput = updateShipmentFeePreview;
  $("sh-express").onchange = updateShipmentFeePreview;

  $("login-form").onsubmit = async (e) => {
    e.preventDefault();
    try {
      const res = await api("/api/auth/login", {
        method: "POST",
        body: JSON.stringify({
          username: $("login-username").value.trim(),
          password: $("login-password").value
        })
      });
      state.token = res.accessToken;
      state.user = res.user;
      sessionStorage.setItem(TOKEN_KEY, res.accessToken);
      sessionStorage.setItem(USER_KEY, JSON.stringify(res.user));
      closeModal("modal-login");
      renderAuthState();
      switchTab("dashboard");
      toast(`Xin chào, ${res.user.fullName}!`, "success");
    } catch (err) {
      toast(err.message, "error");
    }
  };

  $("password-form").onsubmit = async (e) => {
    e.preventDefault();
    try {
      await api("/api/auth/change-password", {
        method: "POST",
        body: JSON.stringify({
          currentPassword: $("pw-current").value,
          newPassword: $("pw-new").value
        })
      });
      closeModal("modal-password");
      toast("Đã đổi mật khẩu thành công.", "success");
    } catch (err) {
      toast(err.message, "error");
    }
  };

  $("shipment-form").onsubmit = async (e) => {
    e.preventDefault();
    const editingCode = $("sh-editing-code").value;
    const payload = {
      senderName: $("sh-sender-name").value.trim(),
      senderPhone: $("sh-sender-phone").value.trim(),
      originAddress: $("sh-origin").value.trim(),
      receiverName: $("sh-receiver-name").value.trim(),
      receiverPhone: $("sh-receiver-phone").value.trim(),
      destinationAddress: $("sh-destination").value.trim(),
      weightKg: Number($("sh-weight").value),
      isExpress: $("sh-express").checked,
      note: $("sh-note").value.trim() || null
    };

    try {
      if (editingCode) {
        await api(`/api/shipments/${encodeURIComponent(editingCode)}`, {
          method: "PUT",
          body: JSON.stringify(payload)
        });
        toast(`Đã cập nhật bưu gửi ${editingCode}.`, "success");
      } else {
        const created = await api("/api/shipments", {
          method: "POST",
          body: JSON.stringify(payload)
        });
        toast(`Đã tạo bưu gửi ${created.trackingCode}!`, "success");
      }
      closeModal("modal-shipment");
      if (state.activeTab === "shipments") loadShipments(1);
      else switchTab("shipments");
    } catch (err) {
      toast(err.message, "error");
    }
  };

  $("filter-form").onsubmit = (e) => { e.preventDefault(); loadShipments(1); };
  $("btn-reset-filter").onclick = () => { $("filter-form").reset(); loadShipments(1); };
  $("notif-filter-form").onsubmit = (e) => { e.preventDefault(); loadNotifications(1); };

  $("shipments-tbody").onclick = async (e) => {
    const btn = e.target.closest("button[data-action]");
    if (!btn) return;
    const { action, code } = btn.dataset;
    if (action === "detail") openDetailModal(code);
    if (action === "edit") openEditModal(code);
    if (action === "delete" && confirm(`Bạn chắc chắn muốn xóa vĩnh viễn bưu gửi ${code}?`)) {
      try {
        await api(`/api/shipments/${encodeURIComponent(code)}`, { method: "DELETE" });
        toast(`Đã xóa bưu gửi ${code}.`, "success");
        loadShipments(state.shipmentPage);
      } catch (err) {
        toast(err.message, "error");
      }
    }
  };

  $("user-form").onsubmit = async (e) => {
    e.preventDefault();
    try {
      await api("/api/users", {
        method: "POST",
        body: JSON.stringify({
          username: $("u-username").value.trim(),
          fullName: $("u-fullname").value.trim(),
          email: $("u-email").value.trim(),
          password: $("u-password").value,
          role: $("u-role").value
        })
      });
      closeModal("modal-user");
      toast("Đã tạo tài khoản mới.", "success");
      loadUsers();
    } catch (err) {
      toast(err.message, "error");
    }
  };

  $("users-tbody").onclick = async (e) => {
    const btn = e.target.closest("button[data-user-id]");
    if (!btn) return;
    const id = btn.dataset.userId;
    const isActive = btn.dataset.active === "true";
    try {
      await api(`/api/users/${id}/status`, {
        method: "PATCH",
        body: JSON.stringify({ isActive })
      });
      toast(isActive ? "Đã mở khóa tài khoản." : "Đã khóa tài khoản.", "success");
      loadUsers();
    } catch (err) {
      toast(err.message, "error");
    }
  };

  // Init
  loadStatuses();
  renderAuthState();
})();
