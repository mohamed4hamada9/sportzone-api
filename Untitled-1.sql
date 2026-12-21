USE [SportZoneDb];
GO

-- 1) عرض المستخدمين وأدوارهم الحالية
SELECT TOP (20)
       u.[Id],
       u.[FullName],
       u.[Email],
       u.[Role]
FROM [SportZoneDb].[dbo].[Users] AS u
ORDER BY u.[Id] DESC;

-- 2) ترقية الحساب مؤقتًا لاختبار صلاحيات Admin (احذف/علّق بعد الانتهاء)
UPDATE [SportZoneDb].[dbo].[Users]
SET [Role] = N'Admin'
WHERE [Email] = N'mohamed@example.com';

-- 3) فحص آخر 5 طلبات مع حالة TrackingTokenHash للضيوف
SELECT TOP (5)
       o.[Id],
       o.[UserId],
       CASE WHEN o.[TrackingTokenHash] IS NULL THEN 0 ELSE 1 END AS HasTrackingHash,
       o.[FullName],
       o.[Email],
       o.[Phone],
       o.[Address],
       o.[City],
       o.[PostalCode],
       o.[Notes],
       o.[TotalAmount],
       o.[CreatedAtUtc]
FROM [SportZoneDb].[dbo].[Orders] AS o
ORDER BY o.[Id] DESC;

SELECT TOP (20)
       oi.[Id],
       oi.[OrderId],
       oi.[ProductId],
       oi.[Quantity],
       oi.[UnitPrice]
FROM [SportZoneDb].[dbo].[OrderItems] AS oi
ORDER BY oi.[Id] DESC;

SELECT o.[Id]           AS OrderId,
       o.[UserId],
       o.[FullName],
       o.[Email],
       o.[City],
       o.[TotalAmount],
       o.[CreatedAtUtc],
       oi.[Id]          AS OrderItemId,
       oi.[ProductId],
       p.[Name]         AS ProductName,
       oi.[Quantity],
       oi.[UnitPrice],
       (oi.[Quantity] * oi.[UnitPrice]) AS LineTotal
FROM [SportZoneDb].[dbo].[Orders] AS o
LEFT JOIN [SportZoneDb].[dbo].[OrderItems] AS oi
       ON oi.[OrderId] = o.[Id]
LEFT JOIN [SportZoneDb].[dbo].[Products] AS p
       ON p.[Id] = oi.[ProductId]
ORDER BY o.[Id] DESC, oi.[Id] ASC;

-- 4) إرجاع الحساب إلى Customer بعد إنهاء اختبار Admin
-- UPDATE [SportZoneDb].[dbo].[Users]
-- SET [Role] = N'Customer'
-- WHERE [Email] = N'mohamed@example.com';