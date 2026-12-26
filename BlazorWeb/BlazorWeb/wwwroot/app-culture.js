// Культура интерфейса публикуется сервером в атрибуте lang корневого html (App.razor).
// WASM читает её при старте (CultureBootstrap), чтобы локализатор и форматтеры политик
// работали на том же языке, что и SSR-часть.
window.libraryApp = window.libraryApp || {};
window.libraryApp.getCulture = function () {
    return document.documentElement.lang || null;
};
