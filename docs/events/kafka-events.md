# Kafka event contract v1
Topic: `cinema.events.v1` (partition key = aggregateId). Envelope theo event-envelope.schema.json. EventID duy nhất; outbox publisher đọc unpublished rows và cập nhật sau khi broker ack; consumer ghi su_kien_da_xu_ly trong cùng transaction với state. Retry có backoff, DLQ sau ngưỡng. Không phát mật khẩu/hash/JWT hoặc dữ liệu thanh toán thật.
| Event | Producer | Consumer | Payload tối thiểu |
|---|---|---|---|
| showtime.created | showtime | booking/report | showtimeId,movieId,auditoriumId,startsAt,endsAt |
| booking.held/expired/cancelled | booking | realtime | reservationId,showtimeId,seatIds,status,expiresAt |
| payment.succeeded/failed | payment | booking | paymentId,reservationId,amount,status |
| booking.confirmed | booking | payment/ticket/report | reservationId,userId,showtimeId,items,total |
| invoice.issued | payment | report | invoiceId,reservationId,paymentId,userId,total |
| ticket.issued | ticket | notification | ticketId,reservationId,seatLabel,showtimeId,userId |
| booking.refund_requested | booking | payment | reservationId,refundId,paymentId,amount,userId |
| booking.payment_rejected | booking | payment | paymentId,reservationId,amount,reason |
| payment.refunded | payment | booking/report | paymentId,reservationId,refundId,amount |
| booking.refunded | booking | ticket/report | reservationId,refundId,paymentId,amount |
| booking.exchange_requested | booking | payment | exchangeId (id),old/newReservationId,old/newPaymentId,difference,fee |
| payment.exchange_settled | payment | booking | ExchangeOrder, status SUCCESS/FAILED |
| booking.exchange_failed | booking | payment/ticket | ExchangeOrder, status FAILED |
| booking.exchanged | booking | ticket/report | ExchangeOrder, old/newReservationId,difference,fee |
| ticket.checked_in/cancelled | ticket | report | ticketId,reservationId,status |
Schema là hợp đồng thiết kế mục 2.5, chưa khẳng định mọi producer/consumer đã triển khai.
Mục 5.2: publisher/consumer Booking và Payment đã được viết; topic DLQ cinema.events.v1.dlq. Luồng thử nghiệm đã xác nhận Inbox chống lặp và bù trừ; chưa chạy broker Kafka thật.