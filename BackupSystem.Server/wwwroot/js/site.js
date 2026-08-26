document.addEventListener("DOMContentLoaded", function () {
    const themeToggleBtn = document.getElementById("theme-toggle");
    if (themeToggleBtn) {
        const currentTheme = localStorage.getItem("theme");

        // Sayfa yüklendiğinde kullanıcının eski tercihini hatırla
        if (currentTheme === "dark") {
            document.documentElement.setAttribute("data-theme", "dark");
            themeToggleBtn.innerHTML = "☀️";
        }

        // Butona tıklandığında temayı değiştir
        themeToggleBtn.addEventListener("click", function () {
            let theme = document.documentElement.getAttribute("data-theme");

            if (theme === "dark") {
                document.documentElement.removeAttribute("data-theme");
                localStorage.setItem("theme", "light");
                themeToggleBtn.innerHTML = "🌙";
            } else {
                document.documentElement.setAttribute("data-theme", "dark");
                localStorage.setItem("theme", "dark");
                themeToggleBtn.innerHTML = "☀️";
            }
        });
    }
});

// --- 1. MODAL VE SEKME (TAB) FONKSİYONLARI ---
function openModal(id) {
    document.getElementById(id).style.display = "block";
}

function closeModal(id) {
    document.getElementById(id).style.display = "none";
}

window.onclick = function (e) {
    if (e.target.classList.contains("custom-modal")) e.target.style.display = "none";
}

function switchTab(evt, tabId) {
    var modalContent = evt.currentTarget.closest('.modal-content');
    Array.from(modalContent.getElementsByClassName("tab-pane")).forEach(t => {
        t.style.display = "none";
        t.classList.remove("active");
    });

    Array.from(modalContent.getElementsByClassName("tab-btn")).forEach(b => {
        b.classList.remove("active");
    });

    var targetTab = document.getElementById(tabId);
    targetTab.style.display = "block";
    targetTab.classList.add("active");
    evt.currentTarget.classList.add("active");
}

// --- 2. KLASÖR SEÇİCİ (BROWSE) FONKSİYONLARI ---
let currentTargetInputId = '';
let currentBrowsePath = '';
let isSubFolderMode = false;
let baseFolderPath = '';

function openFolderPicker(inputId) {
    currentTargetInputId = inputId;
    currentBrowsePath = ''; // Boş bırakınca sürücüleri getirir
    document.getElementById('folder-picker-modal').style.display = 'block';
    loadDirectories('');
}

function openSubFolderPicker(inputId, targetDirId) {
    let targetDir = document.getElementById(targetDirId).value;
    if (!targetDir || targetDir.trim() === '') {
        alert('Lütfen önce Yedeklenecek Hedef Dizini (Tam Yol) belirleyin!');
        return;
    }
    currentTargetInputId = inputId;
    currentBrowsePath = targetDir;
    baseFolderPath = targetDir.toLowerCase();
    isSubFolderMode = true;
    document.getElementById('folder-picker-modal').style.display = 'block';
    loadDirectories(targetDir);
}

function closeFolderPicker() {
    document.getElementById('folder-picker-modal').style.display = 'none';
}

function loadDirectories(path) {
    fetch(`/Machines/GetLocalDirectories?path=${encodeURIComponent(path)}`)
        .then(response => {
            if (!response.ok) throw new Error('Erişim engellendi.');
            return response.json();
        })
        .then(data => {
            currentBrowsePath = path;
            document.getElementById('current-path-text').innerText = path === '' ? '🖥️ Bilgisayarım (Sürücüler)' : path;

            let list = document.getElementById('folder-list');
            list.innerHTML = '';

            data.forEach(item => {
                let nextPath = path === '' ? item : (path.endsWith('\\') ? path + item : path + '\\' + item);

                let div = document.createElement('div');
                div.style = "padding: 8px 10px; cursor: pointer; border-bottom: 1px solid var(--border-color); display: flex; align-items: center; gap: 8px; color: var(--text-color); transition: 0.2s;";
                div.onmouseover = function () { this.style.backgroundColor = 'rgba(13, 110, 253, 0.1)'; };
                div.onmouseout = function () { this.style.backgroundColor = 'transparent'; };

                let icon = path === '' ? '💾' : '📁';
                div.innerHTML = `
    <span>${icon}</span>
    <span>${item}</span>`;

                div.onclick = () => loadDirectories(nextPath);
                list.appendChild(div);
            });
        })
        .catch(err => {
            alert('⚠️ Bu klasöre erişim izni yok veya sistem klasörü.');
        });
}

function goUpDirectory() {
    if (!currentBrowsePath) return;

    if (isSubFolderMode && currentBrowsePath.toLowerCase() === baseFolderPath) {
        alert('Hedef dizinin daha üstüne çıkamazsınız!');
        return;
    }

    let lastSlash = currentBrowsePath.lastIndexOf('\\');
    if (lastSlash > 0) {
        let parent = currentBrowsePath.substring(0, lastSlash);
        if (parent.length === 2 && parent.endsWith(':')) parent += '\\';
        loadDirectories(parent);
    } else {
        if (!isSubFolderMode) loadDirectories('');
    }
}

function confirmFolderSelection() {
    if (currentBrowsePath && currentTargetInputId) {
        if (isSubFolderMode) {
            if (currentBrowsePath.toLowerCase() === baseFolderPath) {
                alert('Ana dizinin kendisini hariç tutamazsınız! Lütfen içeri girip bir klasör seçin.');
                return;
            }
            let folderName = currentBrowsePath.substring(currentBrowsePath.lastIndexOf('\\') + 1);
            let existingValue = document.getElementById(currentTargetInputId).value;
            let folderArray = existingValue ? existingValue.split(',').map(e => e.trim()).filter(e => e !== '') : [];

            if (!folderArray.includes(folderName)) folderArray.push(folderName);
            document.getElementById(currentTargetInputId).value = folderArray.join(', ');
        } else {
            document.getElementById(currentTargetInputId).value = currentBrowsePath;
        }
    }
    closeFolderPicker();
}

function updateExtensions(hiddenId, checkbox) {
    let hiddenInput = document.getElementById(hiddenId);
    let currentArray = hiddenInput.value ? hiddenInput.value.split(',').map(e => e.trim()).filter(e => e !== '') : [];

    if (checkbox.checked) {
        if (!currentArray.includes(checkbox.value)) currentArray.push(checkbox.value);
    } else {
        currentArray = currentArray.filter(e => e !== checkbox.value);
    }
    hiddenInput.value = currentArray.join(', ');
}
