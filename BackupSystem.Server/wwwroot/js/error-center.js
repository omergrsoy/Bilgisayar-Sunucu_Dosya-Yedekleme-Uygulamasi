// ==========================================
// HATA MERKEZİ SEKME VE DETAY KONTROLLERİ
// ==========================================

function switchMainTab(tabName) {
    document.querySelectorAll('.sidebar-tab').forEach(el => el.classList.remove('active'));
    event.currentTarget.classList.add('active');

    if (tabName === 'settings') {
        document.getElementById('detail-view').style.display = 'none';
        document.getElementById('settings-view').style.display = 'block';
    } else {
        document.getElementById('settings-view').style.display = 'none';
        document.getElementById('detail-view').style.display = 'none'; // Detay ekranını temizle
    }
}

function showLogDetails(id, machine, message, time, details, level, machineId) {
    document.getElementById('detail-view').style.display = 'block';
    document.getElementById('settings-view').style.display = 'none';

    document.querySelectorAll('.log-item').forEach(el => el.classList.remove('active'));
    event.currentTarget.classList.add('active');

    document.getElementById('detail-machine').innerText = machine;
    document.getElementById('detail-time').innerText = time;
    document.getElementById('detail-message').innerText = message;
    document.getElementById('detail-stack').innerText = details || "Detaylı log kaydı yok.";

    // "Makine Detaylarını Gör" Butonunu İlgili Makine Modalı ile Dinamik Eşleştirme
    let openModalBtn = document.getElementById('open-modal-btn');
    if (machineId && machineId > 0) {
        openModalBtn.style.display = 'inline-block';
        openModalBtn.setAttribute('onclick', "openModal('modal-detay-" + machineId + "')");
    } else {
        openModalBtn.style.display = 'none';
    }

    let icon = document.getElementById('detail-icon');
    let status = document.getElementById('detail-status');

    if (level === 'Error') {
        icon.className = 'icon-error';
        icon.innerText = '✖';
        icon.style.background = 'rgba(220,53,69,0.2)';
        icon.style.color = '#dc3545';

        status.className = 'badge-custom badge-passive';
        status.innerText = 'KRİTİK HATA';
    } else {
        icon.className = 'icon-warning';
        icon.innerText = '⚠️';
        icon.style.background = 'rgba(253,126,20,0.2)';
        icon.style.color = '#fd7e14';

        status.className = 'badge-custom badge-warning';
        status.innerText = 'UYARI';
    }
}