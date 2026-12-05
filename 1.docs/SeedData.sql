-- =========================================================================================
-- CONSISTENT SEED DATA SCRIPT ACROSS 3 DATABASES (AuthDb, CustomerDb, OrderDb)
-- =========================================================================================
-- Updated: 2026-02-25  —  Matches the current Models (Guid PK, enum int)
-- Instructions:
--   Run each section in the corresponding database on pgAdmin / DBeaver.
--   Common password: Pass@123  (bcrypt hash provided below)
-- =========================================================================================
-- GUID CONVENTIONS:
--   Role:       11111111-1111-4111-8111-1111111111xx
--   Permission: 22222222-2222-4222-8222-2222222222xx
--   User:       aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaa01..20
--   Customer:   aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaa01..20  (same as User)
--   Order:      bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb01..20
--   OrderItem:  cccccccc-cccc-4ccc-8ccc-cccccccccc01..40
--   Product(dummy):dddddddd-dddd-4ddd-8ddd-dddddddddd01..10
-- =========================================================================================


-- ==========================================
-- 🔴 PART 1: RUN IN DATABASE "AuthDb" 🔴
-- ==========================================

-- 1. Delete old data
TRUNCATE TABLE "RolePermissions" CASCADE;
TRUNCATE TABLE "Permissions" RESTART IDENTITY CASCADE;
TRUNCATE TABLE "Users" CASCADE;
TRUNCATE TABLE "Roles" RESTART IDENTITY CASCADE;

-- ─── 2. ROLES (4 roles) ───
INSERT INTO "Roles" ("Id", "Name", "Description", "IsActive", "CreatedAt", "UpdatedAt") VALUES
('11111111-1111-4111-8111-111111111101', 'SUPER_ADMIN', 'Top-level administrator',      true, NOW(), NOW()),
('11111111-1111-4111-8111-111111111102', 'ADMIN',       'System administrator',          true, NOW(), NOW()),
('11111111-1111-4111-8111-111111111103', 'STAFF',       'Sales staff',                   true, NOW(), NOW()),
('11111111-1111-4111-8111-111111111104', 'USER',        'Regular customer',              true, NOW(), NOW());

-- ─── 3. PERMISSIONS (20 permissions) ───
INSERT INTO "Permissions" ("Id", "Name", "ApiPath", "Method", "Module", "CreatedAt", "UpdatedAt") VALUES
-- AUTH module
('22222222-2222-4222-8222-222222222201', 'View profile',           '/api/v1/auth/account',      'GET',    'AUTH',      NOW(), NOW()),
('22222222-2222-4222-8222-222222222202', 'Change password',        '/api/v1/auth/password',      'PUT',    'AUTH',      NOW(), NOW()),
-- ROLE module
('22222222-2222-4222-8222-222222222203', 'View Role list',         '/api/v1/roles',              'GET',    'ROLE',      NOW(), NOW()),
('22222222-2222-4222-8222-222222222204', 'Create Role',            '/api/v1/roles',              'POST',   'ROLE',      NOW(), NOW()),
('22222222-2222-4222-8222-222222222205', 'Update Role',            '/api/v1/roles/{id}',         'PUT',    'ROLE',      NOW(), NOW()),
('22222222-2222-4222-8222-222222222206', 'Delete Role',            '/api/v1/roles/{id}',         'DELETE', 'ROLE',      NOW(), NOW()),
-- PERMISSION module
('22222222-2222-4222-8222-222222222207', 'View Permission list',   '/api/v1/permissions',      'GET',    'PERMISSION', NOW(), NOW()),
('22222222-2222-4222-8222-222222222208', 'Create Permission',      '/api/v1/permissions',        'POST',   'PERMISSION', NOW(), NOW()),
('22222222-2222-4222-8222-222222222209', 'Update Permission',      '/api/v1/permissions/{id}',   'PUT',    'PERMISSION', NOW(), NOW()),
('22222222-2222-4222-8222-222222222210', 'Delete Permission',      '/api/v1/permissions/{id}',   'DELETE', 'PERMISSION', NOW(), NOW()),
-- USER module
('22222222-2222-4222-8222-222222222211', 'View User list',         '/api/v1/users',              'GET',    'USER',      NOW(), NOW()),
('22222222-2222-4222-8222-222222222212', 'Update User',            '/api/v1/users/{id}',         'PUT',    'USER',      NOW(), NOW()),
('22222222-2222-4222-8222-222222222213', 'Delete User',            '/api/v1/users/{id}',         'DELETE', 'USER',      NOW(), NOW()),
-- CUSTOMER module
('22222222-2222-4222-8222-222222222214', 'View Customer list',     '/api/customers',             'GET',    'CUSTOMER',  NOW(), NOW()),
('22222222-2222-4222-8222-222222222215', 'Update Customer',        '/api/customers/{id}',        'PUT',    'CUSTOMER',  NOW(), NOW()),
('22222222-2222-4222-8222-222222222216', 'Delete Customer',        '/api/customers/{id}',        'DELETE', 'CUSTOMER',  NOW(), NOW()),
-- ORDER module
('22222222-2222-4222-8222-222222222217', 'View Order list',        '/api/orders',                'GET',    'ORDER',     NOW(), NOW()),
('22222222-2222-4222-8222-222222222218', 'Create Order',           '/api/orders',                'POST',   'ORDER',     NOW(), NOW()),
('22222222-2222-4222-8222-222222222219', 'Update Order',           '/api/orders/{id}',           'PUT',    'ORDER',     NOW(), NOW()),
('22222222-2222-4222-8222-222222222220', 'Delete/Cancel Order',    '/api/orders/{id}',           'DELETE', 'ORDER',     NOW(), NOW());

-- ─── 4. ROLE – PERMISSION (mapping) ───
-- SUPER_ADMIN: ALL 20 permissions
INSERT INTO "RolePermissions" ("PermissionsId", "RolesId") VALUES
('22222222-2222-4222-8222-222222222201', '11111111-1111-4111-8111-111111111101'),
('22222222-2222-4222-8222-222222222202', '11111111-1111-4111-8111-111111111101'),
('22222222-2222-4222-8222-222222222203', '11111111-1111-4111-8111-111111111101'),
('22222222-2222-4222-8222-222222222204', '11111111-1111-4111-8111-111111111101'),
('22222222-2222-4222-8222-222222222205', '11111111-1111-4111-8111-111111111101'),
('22222222-2222-4222-8222-222222222206', '11111111-1111-4111-8111-111111111101'),
('22222222-2222-4222-8222-222222222207', '11111111-1111-4111-8111-111111111101'),
('22222222-2222-4222-8222-222222222208', '11111111-1111-4111-8111-111111111101'),
('22222222-2222-4222-8222-222222222209', '11111111-1111-4111-8111-111111111101'),
('22222222-2222-4222-8222-222222222210', '11111111-1111-4111-8111-111111111101'),
('22222222-2222-4222-8222-222222222211', '11111111-1111-4111-8111-111111111101'),
('22222222-2222-4222-8222-222222222212', '11111111-1111-4111-8111-111111111101'),
('22222222-2222-4222-8222-222222222213', '11111111-1111-4111-8111-111111111101'),
('22222222-2222-4222-8222-222222222214', '11111111-1111-4111-8111-111111111101'),
('22222222-2222-4222-8222-222222222215', '11111111-1111-4111-8111-111111111101'),
('22222222-2222-4222-8222-222222222216', '11111111-1111-4111-8111-111111111101'),
('22222222-2222-4222-8222-222222222217', '11111111-1111-4111-8111-111111111101'),
('22222222-2222-4222-8222-222222222218', '11111111-1111-4111-8111-111111111101'),
('22222222-2222-4222-8222-222222222219', '11111111-1111-4111-8111-111111111101'),
('22222222-2222-4222-8222-222222222220', '11111111-1111-4111-8111-111111111101');

-- ADMIN: Manage User, Customer, Order + view Role/Permission + Auth
INSERT INTO "RolePermissions" ("PermissionsId", "RolesId") VALUES
('22222222-2222-4222-8222-222222222201', '11111111-1111-4111-8111-111111111102'),
('22222222-2222-4222-8222-222222222202', '11111111-1111-4111-8111-111111111102'),
('22222222-2222-4222-8222-222222222203', '11111111-1111-4111-8111-111111111102'),
('22222222-2222-4222-8222-222222222207', '11111111-1111-4111-8111-111111111102'),
('22222222-2222-4222-8222-222222222211', '11111111-1111-4111-8111-111111111102'),
('22222222-2222-4222-8222-222222222212', '11111111-1111-4111-8111-111111111102'),
('22222222-2222-4222-8222-222222222213', '11111111-1111-4111-8111-111111111102'),
('22222222-2222-4222-8222-222222222214', '11111111-1111-4111-8111-111111111102'),
('22222222-2222-4222-8222-222222222215', '11111111-1111-4111-8111-111111111102'),
('22222222-2222-4222-8222-222222222216', '11111111-1111-4111-8111-111111111102'),
('22222222-2222-4222-8222-222222222217', '11111111-1111-4111-8111-111111111102'),
('22222222-2222-4222-8222-222222222218', '11111111-1111-4111-8111-111111111102'),
('22222222-2222-4222-8222-222222222219', '11111111-1111-4111-8111-111111111102'),
('22222222-2222-4222-8222-222222222220', '11111111-1111-4111-8111-111111111102');

-- STAFF: View + create Order, view Customer, Auth
INSERT INTO "RolePermissions" ("PermissionsId", "RolesId") VALUES
('22222222-2222-4222-8222-222222222201', '11111111-1111-4111-8111-111111111103'),
('22222222-2222-4222-8222-222222222202', '11111111-1111-4111-8111-111111111103'),
('22222222-2222-4222-8222-222222222214', '11111111-1111-4111-8111-111111111103'),
('22222222-2222-4222-8222-222222222217', '11111111-1111-4111-8111-111111111103'),
('22222222-2222-4222-8222-222222222218', '11111111-1111-4111-8111-111111111103'),
('22222222-2222-4222-8222-222222222219', '11111111-1111-4111-8111-111111111103');

-- USER: View profile only, change password, view own Orders, create Order
INSERT INTO "RolePermissions" ("PermissionsId", "RolesId") VALUES
('22222222-2222-4222-8222-222222222201', '11111111-1111-4111-8111-111111111104'),
('22222222-2222-4222-8222-222222222202', '11111111-1111-4111-8111-111111111104'),
('22222222-2222-4222-8222-222222222217', '11111111-1111-4111-8111-111111111104'),
('22222222-2222-4222-8222-222222222218', '11111111-1111-4111-8111-111111111104');

-- ─── 5. USERS (20 accounts) ─── Password: Pass@123
INSERT INTO "Users" ("Id", "RoleId", "Username", "Email", "PasswordHash", "IsActive", "CreatedAt", "UpdatedAt", "RefreshToken") VALUES
-- 2 Super Admin
('aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa', '11111111-1111-4111-8111-111111111101', 'superadmin',   'superadmin@shop.vn',  '$2a$11$N/4X77aB0YmI7W/yItvV/elIfs.9t1QhP/Yv.kG/0K/x338fLq.36', true,  NOW(), NOW(), NULL),
-- 2 Admin
('aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa1', '11111111-1111-4111-8111-111111111102', 'admin01',      'admin01@shop.vn',     '$2a$11$N/4X77aB0YmI7W/yItvV/elIfs.9t1QhP/Yv.kG/0K/x338fLq.36', true,  NOW(), NOW(), NULL),
('aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa2', '11111111-1111-4111-8111-111111111102', 'admin02',      'admin02@shop.vn',     '$2a$11$N/4X77aB0YmI7W/yItvV/elIfs.9t1QhP/Yv.kG/0K/x338fLq.36', true,  NOW(), NOW(), NULL),
-- 3 Staff
('aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa3', '11111111-1111-4111-8111-111111111103', 'staff01',      'staff01@shop.vn',     '$2a$11$N/4X77aB0YmI7W/yItvV/elIfs.9t1QhP/Yv.kG/0K/x338fLq.36', true,  NOW(), NOW(), NULL),
('aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa4', '11111111-1111-4111-8111-111111111103', 'staff02',      'staff02@shop.vn',     '$2a$11$N/4X77aB0YmI7W/yItvV/elIfs.9t1QhP/Yv.kG/0K/x338fLq.36', true,  NOW(), NOW(), NULL),
('aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa5', '11111111-1111-4111-8111-111111111103', 'staff03',      'staff03@shop.vn',     '$2a$11$N/4X77aB0YmI7W/yItvV/elIfs.9t1QhP/Yv.kG/0K/x338fLq.36', false, NOW(), NOW(), NULL),
-- 14 Users (customers)
('aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa6', '11111111-1111-4111-8111-111111111104', 'nguyenvanan',  'an.nguyen@gmail.com',    '$2a$11$N/4X77aB0YmI7W/yItvV/elIfs.9t1QhP/Yv.kG/0K/x338fLq.36', true,  NOW(), NOW(), NULL),
('aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa7', '11111111-1111-4111-8111-111111111104', 'tranthihanh',  'hanh.tran@gmail.com',    '$2a$11$N/4X77aB0YmI7W/yItvV/elIfs.9t1QhP/Yv.kG/0K/x338fLq.36', true,  NOW(), NOW(), NULL),
('aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa8', '11111111-1111-4111-8111-111111111104', 'lehoangcuong', 'cuong.le@gmail.com',     '$2a$11$N/4X77aB0YmI7W/yItvV/elIfs.9t1QhP/Yv.kG/0K/x338fLq.36', true,  NOW(), NOW(), NULL),
('aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa9', '11111111-1111-4111-8111-111111111104', 'phamminhthu',  'thu.pham@gmail.com',     '$2a$11$N/4X77aB0YmI7W/yItvV/elIfs.9t1QhP/Yv.kG/0K/x338fLq.36', true,  NOW(), NOW(), NULL),
('aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaa10', '11111111-1111-4111-8111-111111111104', 'voquangduc',   'duc.vo@gmail.com',       '$2a$11$N/4X77aB0YmI7W/yItvV/elIfs.9t1QhP/Yv.kG/0K/x338fLq.36', true,  NOW(), NOW(), NULL),
('aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaa11', '11111111-1111-4111-8111-111111111104', 'doanmaihuong', 'huong.doan@gmail.com',   '$2a$11$N/4X77aB0YmI7W/yItvV/elIfs.9t1QhP/Yv.kG/0K/x338fLq.36', true,  NOW(), NOW(), NULL),
('aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaa12', '11111111-1111-4111-8111-111111111104', 'buivankhoa',   'khoa.bui@gmail.com',     '$2a$11$N/4X77aB0YmI7W/yItvV/elIfs.9t1QhP/Yv.kG/0K/x338fLq.36', true,  NOW(), NOW(), NULL),
('aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaa13', '11111111-1111-4111-8111-111111111104', 'hothanhlam',   'lam.ho@gmail.com',       '$2a$11$N/4X77aB0YmI7W/yItvV/elIfs.9t1QhP/Yv.kG/0K/x338fLq.36', true,  NOW(), NOW(), NULL),
('aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaa14', '11111111-1111-4111-8111-111111111104', 'dangthimai',   'mai.dang@gmail.com',     '$2a$11$N/4X77aB0YmI7W/yItvV/elIfs.9t1QhP/Yv.kG/0K/x338fLq.36', true,  NOW(), NOW(), NULL),
('aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaa15', '11111111-1111-4111-8111-111111111104', 'lythanhson',   'son.ly@gmail.com',       '$2a$11$N/4X77aB0YmI7W/yItvV/elIfs.9t1QhP/Yv.kG/0K/x338fLq.36', true,  NOW(), NOW(), NULL),
('aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaa16', '11111111-1111-4111-8111-111111111104', 'ngothiphuong', 'phuong.ngo@gmail.com',   '$2a$11$N/4X77aB0YmI7W/yItvV/elIfs.9t1QhP/Yv.kG/0K/x338fLq.36', false, NOW(), NOW(), NULL),
('aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaa17', '11111111-1111-4111-8111-111111111104', 'truongvantai', 'tai.truong@gmail.com',   '$2a$11$N/4X77aB0YmI7W/yItvV/elIfs.9t1QhP/Yv.kG/0K/x338fLq.36', true,  NOW(), NOW(), NULL),
('aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaa18', '11111111-1111-4111-8111-111111111104', 'caothiyen',    'yen.cao@gmail.com',      '$2a$11$N/4X77aB0YmI7W/yItvV/elIfs.9t1QhP/Yv.kG/0K/x338fLq.36', true,  NOW(), NOW(), NULL),
('aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaa19', '11111111-1111-4111-8111-111111111104', 'luuducbao',    'bao.luu@gmail.com',      '$2a$11$N/4X77aB0YmI7W/yItvV/elIfs.9t1QhP/Yv.kG/0K/x338fLq.36', true,  NOW(), NOW(), NULL);


-- ==============================================
-- 🟢 PART 2: RUN IN DATABASE "CustomerDb" 🟢
-- ==============================================
TRUNCATE TABLE "Customers" CASCADE;

-- GUIDs match Users in AuthDb (simulated UserRegisteredEvent sync)
-- Status enum: 0=Active, 1=Blocked
INSERT INTO "Customers" ("Id", "FullName", "Phone", "Email", "Address", "TotalSpent", "DebtAmount", "Status", "IsDeleted", "CreatedAt", "UpdatedAt") VALUES
-- Admin & Staff (retain Customer records for consistency)
('aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa', 'Super Admin',        '0900000000', 'superadmin@shop.vn',  'Company office',              0,        0, 0, false, NOW(), NOW()),
('aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa1', 'Admin 01',           '0900000001', 'admin01@shop.vn',     'Company office',              0,        0, 0, false, NOW(), NOW()),
('aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa2', 'Admin 02',           '0900000002', 'admin02@shop.vn',     'Company office',              0,        0, 0, false, NOW(), NOW()),
('aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa3', 'Nhân viên Hùng',     '0900000003', 'staff01@shop.vn',     'Branch office 1',             0,        0, 0, false, NOW(), NOW()),
('aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa4', 'Nhân viên Lan',      '0900000004', 'staff02@shop.vn',     'Branch office 2',             0,        0, 0, false, NOW(), NOW()),
('aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa5', 'Nhân viên Tuấn',     '0900000005', 'staff03@shop.vn',     'Branch office 3',             0,        0, 0, false, NOW(), NOW()),
-- 14 real customers
('aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa6', 'No one',      '0912345601', 'an.nguyen@gmail.com',   '123 Lê Lợi, Q.1, TP.HCM',       4250000,      0, 0, false, NOW(), NOW()),
('aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa7', 'Emily Carter',      '0912345602', 'hanh.tran@gmail.com',   '1935 Oak Avenue, Dallas, TX 75201',   2800000,      0, 0, false, NOW(), NOW()),
('aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa8', 'Daniel Brooks',     '0912345603', 'cuong.le@gmail.com',    '726 Pine Road, Austin, TX 78704',         1620000,      0, 0, false, NOW(), NOW()),
('aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa9', 'Phạm Minh Thư',      '0912345604', 'thu.pham@gmail.com',    '10 Pasteur, Q.3, TP.HCM',        950000, 150000, 0, false, NOW(), NOW()),
('aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaa10', 'Sophia Bennett',        '0912345605', 'duc.vo@gmail.com',      '3518 Cedar Lane, Miami, FL 33130',  3100000,      0, 0, false, NOW(), NOW()),
('aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaa11', 'Olivia Parker',      '0912345606', 'huong.doan@gmail.com',  '1296 Birch Street, Seattle, WA 98101',     780000,      0, 0, false, NOW(), NOW()),
('aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaa12', 'Noah Richardson',        '0912345607', 'khoa.bui@gmail.com',    '5632 Sunset Boulevard, Los Angeles, CA 90028',   1450000,      0, 0, false, NOW(), NOW()),
('aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaa13', 'Anonymous',        '0912345608', 'lam.ho@gmail.com',      '15 Nguyễn Trãi, Q.5, TP.HCM',         0,      0, 0, false, NOW(), NOW()),
('aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaa14', 'Đặng Thị Mai',        '0912345609', 'mai.dang@gmail.com',    '32 An Dương Vương, Q.5, TP.HCM',  890000,      0, 0, false, NOW(), NOW()),
('aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaa15', 'Lucas Morgan',        '0912345610', 'son.ly@gmail.com',      '842 Willow Drive, Denver, CO 80203', 2230000, 200000, 0, false, NOW(), NOW()),
('aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaa16', 'Terima Kichu',      '0912345611', 'phuong.ngo@gmail.com',  '100 Phạm Ngũ Lão, Q.1, TP.HCM',       0,      0, 1, false, NOW(), NOW()),
('aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaa17', 'Freddy Doby',      '0912345612', 'tai.truong@gmail.com',  '8 Điện Biên Phủ, Bình Thạnh',   1100000,      0, 0, false, NOW(), NOW()),
('aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaa18', 'Marina Due',         '0912345613', 'yen.cao@gmail.com',     '77 Nguyễn Thị Minh Khai, Q.3',   560000,      0, 0, false, NOW(), NOW()),
('aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaa19', 'Arisa Hanyu',         '0912345614', 'bao.luu@gmail.com',     '45 Tôn Đức Thắng, Q.1, TP.HCM',  320000,      0, 0, false, NOW(), NOW());


-- ============================================
-- 🔵 PART 3: RUN IN DATABASE "OrderDb" 🔵
-- ============================================
TRUNCATE TABLE "OrderItems" CASCADE;
TRUNCATE TABLE "Orders" CASCADE;

-- Dummy Product table (used in OrderItem):
-- dddddddd-dddd-4ddd-8ddd-dddddddddd01 = Men's T-shirt       150,000
-- dddddddd-dddd-4ddd-8ddd-dddddddddd02 = Jeans               350,000
-- dddddddd-dddd-4ddd-8ddd-dddddddddd03 = Sports shoes        890,000
-- dddddddd-dddd-4ddd-8ddd-dddddddddd04 = Women's handbag     520,000
-- dddddddd-dddd-4ddd-8ddd-dddddddddd05 = Baseball cap         95,000
-- dddddddd-dddd-4ddd-8ddd-dddddddddd06 = Laptop backpack     680,000
-- dddddddd-dddd-4ddd-8ddd-dddddddddd07 = Sunglasses          250,000
-- dddddddd-dddd-4ddd-8ddd-dddddddddd08 = Fashion watch     1,200,000

-- PaymentMethod enum: 0=COD, 1=BankTransfer, 2=VNPay, 3=Momo
-- OrderStatus enum:   0=New, 1=Processing, 2=Shipping, 3=Completed, 4=Cancelled

INSERT INTO "Orders" ("Id", "CustomerId", "CustomerName", "CustomerPhone", "ShippingAddress", "PaymentMethod", "ShippingFee", "Note", "Status", "CreatedAt") VALUES
-- Nguyễn Văn An (5 orders)
('bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb01', 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa6', 'James Anderson', '4827 Maple Street, Chicago, IL 60614',       0, 30000, 'Deliver during business hours',        3, '2025-01-05 10:00:00'),
('bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb02', 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa6', 'James Anderson', '4827 Maple Street, Chicago, IL 60614',       1,     0, '',                           3, '2025-02-10 14:30:00'),
('bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb03', 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa6', 'James Anderson', '4827 Maple Street, Chicago, IL 60614',       3, 15000, '',                           2, '2025-03-05 09:00:00'),
('bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb04', 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa6', 'James Anderson', '4827 Maple Street, Chicago, IL 60614',       2, 10000, 'Weekend delivery',           1, '2025-03-20 14:00:00'),
('bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb05', 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa6', 'James Anderson', '4827 Maple Street, Chicago, IL 60614',       0, 30000, 'Prioritize early delivery',  0, '2025-04-05 16:00:00'),
-- Emily Carter (4 orders)
('bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb06', 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa7', 'Emily Carter',   '0912345602', '1935 Oak Avenue, Dallas, TX 75201',   2, 15000, 'Call before delivery',       3, '2025-01-15 09:00:00'),
('bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb07', 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa7', 'Emily Carter',   '0912345602', '1935 Oak Avenue, Dallas, TX 75201',   0, 30000, 'Pack carefully',             1, '2025-03-01 10:00:00'),
('bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb08', 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa7', 'Emily Carter',   '0912345602', '726 Pine Road, Austin, TX 78704',         0, 20000, '',                           0, '2025-03-15 08:00:00'),
('bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb09', 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa7', 'Emily Carter',   '0912345602', '1935 Oak Avenue, Dallas, TX 75201',   1,     0, '',                           3, '2025-04-01 11:00:00'),
-- Daniel Brooks (3 orders)
('bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb10', 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa8', 'Daniel Brooks',  '0912345603', '726 Pine Road, Austin, TX 78704',         3, 20000, '',                           2, '2025-02-01 08:00:00'),
('bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb11', 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa8', 'Daniel Brooks',  '0912345603', '10 Pasteur, Q.3, TP.HCM',        0, 25000, 'Fragile items',              4, '2025-02-05 16:00:00'),
('bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb12', 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa8', 'Daniel Brooks',  '0912345603', '10 Pasteur, Q.3, TP.HCM',        1,     0, '',                           3, '2025-03-10 15:00:00'),
-- Phạm Minh Thư (2 orders)
('bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb13', 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa9', 'Phạm Minh Thư',   '0912345604', '10 Pasteur, Q.3, TP.HCM',        2, 10000, 'Deliver in the morning',     3, '2025-02-20 10:00:00'),
('bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb14', 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa9', 'Phạm Minh Thư',   '0912345604', '10 Pasteur, Q.3, TP.HCM',        0, 25000, '',                           0, '2025-04-10 14:00:00'),
-- Sophia Bennett (2 orders)
('bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb15', 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaa10', 'Sophia Bennett',    '0912345605', '3518 Cedar Lane, Miami, FL 33130',  1,     0, '',                           3, '2025-01-20 11:00:00'),
('bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb16', 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaa10', 'Sophia Bennett',    '0912345605', '3518 Cedar Lane, Miami, FL 33130',  3, 15000, '',                           1, '2025-03-25 09:00:00'),
-- Lucas Morgan (2 orders)
('bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb17', 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaa15', 'Lucas Morgan',    '0912345610', '842 Willow Drive, Denver, CO 80203', 0, 30000, 'Handle fragile items carefully', 3, '2025-01-25 13:00:00'),
('bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb18', 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaa15', 'Lucas Morgan',    '0912345610', '842 Willow Drive, Denver, CO 80203', 2, 10000, '',                           0, '2025-04-15 10:00:00'),
-- Olivia Parker (1 order)
('bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb19', 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaa11', 'Olivia Parker',  '0912345606', '1296 Birch Street, Seattle, WA 98101',    3, 20000, '',                           3, '2025-02-15 10:00:00'),
-- Noah Richardson (1 order)
('bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb20', 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaa12', 'Noah Richardson',    '0912345607', '5632 Sunset Boulevard, Los Angeles, CA 90028',   1,     0, 'Deliver to the address',     3, '2025-03-08 11:00:00');


-- ─── ORDER ITEMS (each Order has 1-3 items) ───
INSERT INTO "OrderItems" ("Id", "OrderId", "ProductId", "ProductName", "Quantity", "UnitPrice") VALUES
-- Order 01 (An): 2 men's T-shirts + 1 jeans
('cccccccc-cccc-4ccc-8ccc-cccccccccc01', 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb01', 'dddddddd-dddd-4ddd-8ddd-dddddddddd01', 'Men''s T-shirt',       2, 150000),
('cccccccc-cccc-4ccc-8ccc-cccccccccc02', 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb01', 'dddddddd-dddd-4ddd-8ddd-dddddddddd02', 'Jeans',                1, 350000),
-- Order 02 (An): 1 sports shoe pair
('cccccccc-cccc-4ccc-8ccc-cccccccccc03', 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb02', 'dddddddd-dddd-4ddd-8ddd-dddddddddd03', 'Sports shoes',         1, 890000),
-- Order 03 (An): 3 baseball caps
('cccccccc-cccc-4ccc-8ccc-cccccccccc04', 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb03', 'dddddddd-dddd-4ddd-8ddd-dddddddddd05', 'Baseball cap',         3,  95000),
-- Order 04 (An): 1 laptop backpack + 1 sunglasses
('cccccccc-cccc-4ccc-8ccc-cccccccccc05', 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb04', 'dddddddd-dddd-4ddd-8ddd-dddddddddd06', 'Laptop backpack',      1, 680000),
('cccccccc-cccc-4ccc-8ccc-cccccccccc06', 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb04', 'dddddddd-dddd-4ddd-8ddd-dddddddddd07', 'Sunglasses',           1, 250000),
-- Order 05 (An): 1 men's T-shirt + 1 pair of sports shoes + 1 women's handbag
('cccccccc-cccc-4ccc-8ccc-cccccccccc07', 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb05', 'dddddddd-dddd-4ddd-8ddd-dddddddddd01', 'Men''s T-shirt',       1, 150000),
('cccccccc-cccc-4ccc-8ccc-cccccccccc08', 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb05', 'dddddddd-dddd-4ddd-8ddd-dddddddddd03', 'Sports shoes',         1, 890000),
('cccccccc-cccc-4ccc-8ccc-cccccccccc09', 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb05', 'dddddddd-dddd-4ddd-8ddd-dddddddddd04', 'Women''s handbag',     1, 520000),
-- Order 06 (Hạnh): 1 women's handbag + 2 baseball caps
('cccccccc-cccc-4ccc-8ccc-cccccccccc10', 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb06', 'dddddddd-dddd-4ddd-8ddd-dddddddddd04', 'Women''s handbag',     1, 520000),
('cccccccc-cccc-4ccc-8ccc-cccccccccc11', 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb06', 'dddddddd-dddd-4ddd-8ddd-dddddddddd05', 'Baseball cap',         2,  95000),
-- Order 07 (Hạnh): 2 jeans
('cccccccc-cccc-4ccc-8ccc-cccccccccc12', 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb07', 'dddddddd-dddd-4ddd-8ddd-dddddddddd02', 'Jeans',                2, 350000),
-- Order 08 (Hạnh): 1 men's T-shirt
('cccccccc-cccc-4ccc-8ccc-cccccccccc13', 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb08', 'dddddddd-dddd-4ddd-8ddd-dddddddddd01', 'Men''s T-shirt',       1, 150000),
-- Order 09 (Hạnh): 1 fashion watch
('cccccccc-cccc-4ccc-8ccc-cccccccccc14', 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb09', 'dddddddd-dddd-4ddd-8ddd-dddddddddd08', 'Fashion watch',        1, 1200000),
-- Order 10 (Cường): 2 jeans
('cccccccc-cccc-4ccc-8ccc-cccccccccc15', 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb10', 'dddddddd-dddd-4ddd-8ddd-dddddddddd02', 'Jeans',                2, 350000),
-- Order 11 (Cường): 1 pair of sports shoes + 1 baseball cap - Cancelled
('cccccccc-cccc-4ccc-8ccc-cccccccccc16', 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb11', 'dddddddd-dddd-4ddd-8ddd-dddddddddd03', 'Sports shoes',         1, 890000),
('cccccccc-cccc-4ccc-8ccc-cccccccccc17', 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb11', 'dddddddd-dddd-4ddd-8ddd-dddddddddd05', 'Baseball cap',         1,  95000),
-- Order 12 (Cường): 2 men's T-shirts + 1 sunglasses
('cccccccc-cccc-4ccc-8ccc-cccccccccc18', 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb12', 'dddddddd-dddd-4ddd-8ddd-dddddddddd01', 'Men''s T-shirt',       2, 150000),
('cccccccc-cccc-4ccc-8ccc-cccccccccc19', 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb12', 'dddddddd-dddd-4ddd-8ddd-dddddddddd07', 'Sunglasses',           1, 250000),
-- Order 13 (Thư): 1 women's handbag + 1 men's T-shirt
('cccccccc-cccc-4ccc-8ccc-cccccccccc20', 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb13', 'dddddddd-dddd-4ddd-8ddd-dddddddddd04', 'Women''s handbag',     1, 520000),
('cccccccc-cccc-4ccc-8ccc-cccccccccc21', 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb13', 'dddddddd-dddd-4ddd-8ddd-dddddddddd01', 'Men''s T-shirt',       1, 150000),
-- Order 14 (Thư): 1 laptop backpack (new, unprocessed)
('cccccccc-cccc-4ccc-8ccc-cccccccccc22', 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb14', 'dddddddd-dddd-4ddd-8ddd-dddddddddd06', 'Laptop backpack',      1, 680000),
-- Order 15 (Đức): 1 fashion watch + 1 jeans
('cccccccc-cccc-4ccc-8ccc-cccccccccc23', 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb15', 'dddddddd-dddd-4ddd-8ddd-dddddddddd08', 'Fashion watch',        1, 1200000),
('cccccccc-cccc-4ccc-8ccc-cccccccccc24', 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb15', 'dddddddd-dddd-4ddd-8ddd-dddddddddd02', 'Jeans',                1, 350000),
-- Order 16 (Đức): 1 pair of sports shoes - Processing
('cccccccc-cccc-4ccc-8ccc-cccccccccc25', 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb16', 'dddddddd-dddd-4ddd-8ddd-dddddddddd03', 'Sports shoes',         1, 890000),
-- Order 17 (Sơn): 3 men's T-shirts + 2 baseball caps
('cccccccc-cccc-4ccc-8ccc-cccccccccc26', 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb17', 'dddddddd-dddd-4ddd-8ddd-dddddddddd01', 'Men''s T-shirt',       3, 150000),
('cccccccc-cccc-4ccc-8ccc-cccccccccc27', 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb17', 'dddddddd-dddd-4ddd-8ddd-dddddddddd05', 'Baseball cap',         2,  95000),
-- Order 18 (Sơn): 2 sunglasses - New
('cccccccc-cccc-4ccc-8ccc-cccccccccc28', 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb18', 'dddddddd-dddd-4ddd-8ddd-dddddddddd07', 'Sunglasses',           2, 250000),
-- Order 19 (Hương): 1 women's handbag + 1 baseball cap
('cccccccc-cccc-4ccc-8ccc-cccccccccc29', 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb19', 'dddddddd-dddd-4ddd-8ddd-dddddddddd04', 'Women''s handbag',     1, 520000),
('cccccccc-cccc-4ccc-8ccc-cccccccccc30', 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb19', 'dddddddd-dddd-4ddd-8ddd-dddddddddd05', 'Baseball cap',         1,  95000),
-- Order 20 (Khoa): 1 laptop backpack + 1 fashion watch
('cccccccc-cccc-4ccc-8ccc-cccccccccc31', 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb20', 'dddddddd-dddd-4ddd-8ddd-dddddddddd06', 'Laptop backpack',      1, 680000),
('cccccccc-cccc-4ccc-8ccc-cccccccccc32', 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbb20', 'dddddddd-dddd-4ddd-8ddd-dddddddddd08', 'Fashion watch',        1, 1200000);


-- =========================================================================================
-- ✅ SEED DATA SUMMARY
-- =========================================================================================
-- AuthDb:     4 Roles, 20 Permissions, 44 RolePermissions, 20 Users
-- CustomerDb: 20 Customers (IDs match Users)
-- OrderDb:    20 Orders, 32 OrderItems
-- Password:   Pass@123  (bcrypt)
-- Customer TotalSpent is pre-calculated from Completed orders
-- 2 users are Blocked/Inactive: staff03 (IsActive=false), ngothiphuong (Status=Blocked)
-- =========================================================================================
