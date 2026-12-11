(function () {
    "use strict";

    document.addEventListener("DOMContentLoaded", function () {
        const pageHost = document.querySelector("[data-authenticated]");
        const isAuthenticated = pageHost ? pageHost.dataset.authenticated === "true" : true;
        const loginUrl = pageHost && pageHost.dataset.loginUrl ? pageHost.dataset.loginUrl : "/Home/Login";

        const loginModalEl = document.getElementById("belloLoginRequiredModal");
        const loginRedirectBtn = document.getElementById("belloLoginRedirectBtn");
        const loginModal = (loginModalEl && typeof bootstrap !== "undefined")
            ? bootstrap.Modal.getOrCreateInstance(loginModalEl)
            : null;

        function promptLoginFirst() {
            if (loginRedirectBtn) {
                loginRedirectBtn.href = loginUrl;
            }
            if (loginModal) {
                loginModal.show();
            } else {
                window.location.href = loginUrl;
            }
        }

        const storageKey = "bello_favorite_cinemas";
        let favorites = [];

        try {
            favorites = JSON.parse(localStorage.getItem(storageKey) || "[]");
        } catch {
            favorites = [];
        }

        let showOnlyFavorites = false;
        let searchKeyword = "";

        const favButtons = document.querySelectorAll(".btn-toggle-cinema-fav");
        const cinemaCols = document.querySelectorAll(".bello-cinema-col");
        const btnFilterFav = document.getElementById("btnFilterFavorites");
        const searchInput = document.getElementById("cinemaSearchInput");

        function syncCinemaVisibility() {
            favButtons.forEach(function (btn) {
                const id = btn.dataset.cinemaId;
                const isFav = isAuthenticated && favorites.includes(id);
                btn.classList.toggle("is-favorited", isFav);

                const icon = btn.querySelector("i");
                if (icon) {
                    icon.classList.toggle("fa-solid", isFav);
                    icon.classList.toggle("fa-regular", !isFav);
                }
            });

            cinemaCols.forEach(function (col) {
                const id = col.dataset.cinemaId;
                const text = col.dataset.search || "";
                const matchesFav = !showOnlyFavorites || (isAuthenticated && favorites.includes(id));
                const matchesSearch = !searchKeyword || text.includes(searchKeyword);
                col.classList.toggle("is-hidden", !(matchesFav && matchesSearch));
            });

            if (btnFilterFav) {
                btnFilterFav.classList.toggle("active", showOnlyFavorites);
            }
        }

        favButtons.forEach(function (btn) {
            btn.addEventListener("click", function (e) {
                e.stopPropagation();

                if (!isAuthenticated) {
                    promptLoginFirst();
                    return;
                }

                const id = this.dataset.cinemaId;
                if (!id) return;

                if (favorites.includes(id)) {
                    favorites = favorites.filter(function (item) {
                        return item !== id;
                    });
                } else {
                    favorites.push(id);
                }

                localStorage.setItem(storageKey, JSON.stringify(favorites));
                syncCinemaVisibility();
            });
        });

        if (btnFilterFav) {
            btnFilterFav.addEventListener("click", function () {
                if (!isAuthenticated) {
                    promptLoginFirst();
                    return;
                }

                showOnlyFavorites = !showOnlyFavorites;
                syncCinemaVisibility();
            });
        }

        if (searchInput) {
            searchInput.addEventListener("input", function () {
                searchKeyword = this.value.trim().toLowerCase();
                syncCinemaVisibility();
            });
        }

        syncCinemaVisibility();

        const btnOpenMap = document.getElementById("btnOpenCinemaMap");
        const mapModalEl = document.getElementById("cinemaMapModal");
        const mapIframe = document.getElementById("cinemaMapIframe");

        if (btnOpenMap && mapModalEl && typeof bootstrap !== "undefined") {
            const mapModal = bootstrap.Modal.getOrCreateInstance(mapModalEl);

            btnOpenMap.addEventListener("click", function () {
                mapModal.show();
            });

            document.querySelectorAll(".bello-map-list-item").forEach(function (item) {
                item.addEventListener("click", function () {
                    document.querySelectorAll(".bello-map-list-item").forEach(function (i) {
                        i.classList.remove("active");
                    });
                    this.classList.add("active");

                    const query = this.dataset.mapQuery || "";
                    if (mapIframe && query) {
                        mapIframe.src = "https://maps.google.com/maps?q=" + encodeURIComponent(query) + "&output=embed";
                    }
                });
            });
        }
    });
})();