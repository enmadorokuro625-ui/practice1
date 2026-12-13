# Скриншоты Workout Tracker

Интерфейс и запросы сняты на отдельной демонстрационной базе.

| № | Что показано |
| --- | --- |
| 01 | [Vue: активности за месяц](01-vue-month.png), фильтр по месяцу и список тренировок. |
| 02 | [Vue: активности за день](02-vue-day.png), две тренировки и зелёный итог: 45 минут. |
| 03 | [Swagger UI](03-swagger-ui.png): методы для активностей, упражнений и программ. |
| 04 | [Postman: активные упражнения](04-postman-get-active-exercises.jpg), `GET /api/exercises?activeOnly=true`, `200 OK`. |
| 05 | [Postman: все активности](05-postman-get-all-activities.jpg), `GET /api/activities`, `200 OK`. |
| 06 | [Postman: превышение лимита дня](06-postman-daily-limit.jpg), `POST /api/activities`, `409 Conflict` (в сумме больше 1440 минут). |
| 07 | [Postman: создание активности](07-postman-create-activity.jpg), `POST /api/activities`, `201 Created`. |
| 08 | [Postman: итог дня](08-postman-daily-summary.jpg), `GET /api/activities/summary?date=…`, `200 OK`. |
