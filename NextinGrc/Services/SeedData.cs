namespace NextinGrc;

/// <summary>Sample SAP master data (taken from the original project) and the code that loads it.</summary>
public static class SeedData
{
    public static readonly (string Id, string Name, string Dept, string Email)[] Users =
    {
        ("USR_001", "Ahmed Raza", "Finance", "a.raza@gov.pk"),
        ("USR_002", "Sara Malik", "Procurement", "s.malik@gov.pk"),
        ("USR_003", "Ali Hassan", "HR", "a.hassan@gov.pk"),
        ("USR_004", "Fatima Noor", "Finance", "f.noor@gov.pk"),
        ("USR_005", "Usman Tariq", "IT", "u.tariq@gov.pk"),
        ("USR_006", "Zainab Khan", "Audit", "z.khan@gov.pk"),
        ("USR_007", "Bilal Sheikh", "Finance", "b.sheikh@gov.pk"),
        ("USR_008", "Hina Qureshi", "Procurement", "h.qureshi@gov.pk"),
        ("USR_009", "Kamran Iqbal", "Finance", "k.iqbal@gov.pk"),
        ("USR_010", "Ayesha Butt", "Procurement", "a.butt@gov.pk"),
        ("USR_011", "Tariq Mehmood", "Finance", "t.mehmood@gov.pk"),
        ("USR_012", "Sana Aslam", "HR", "s.aslam@gov.pk"),
    };

    public static readonly (string Id, string Description)[] AuthObjects =
    {
        ("F_LFA1_BUK", "Vendor master — company code"),
        ("F_BKPF_BUK", "Accounting document — company code"),
        ("F_REGUP", "Payment run"),
        ("M_BEST_BSA", "Purchase order — document type"),
        ("M_MSEG_BWA", "Goods movement — movement type"),
        ("P_ORGIN", "HR master data"),
        ("S_USR_ADM", "User administration"),
        ("S_BTCH_JOB", "Background job operations"),
        ("S_TABU_DIS", "Table display"),
    };

    public static readonly (string Id, string Name, string Sensitivity, string[] TCodes)[] Roles =
    {
        ("ROLE_FI", "Finance Role", "HIGH", new[] { "XK01", "XK02", "FB01", "F-43" }),
        ("ROLE_MM", "Materials Mgmt", "HIGH", new[] { "XK01", "XK02", "ME21N", "MIGO" }),
        ("ROLE_AP", "Accounts Payable", "MEDIUM", new[] { "FB60", "F-43", "XK02" }),
        ("ROLE_HR", "Human Resources", "MEDIUM", new[] { "PA40", "PA30", "PB10" }),
        ("ROLE_BASIS", "Basis / IT Admin", "HIGH", new[] { "SU01", "SU10", "SM37" }),
        ("ROLE_AUDIT", "Audit / Read-Only", "LOW", new[] { "FB03", "XK03", "SE16" }),
    };

    public static readonly (string Code, string Name, string Sensitivity, string ObjectId)[] TCodes =
    {
        ("XK01", "Create Vendor", "CRITICAL", "F_LFA1_BUK"),
        ("XK02", "Modify Vendor", "CRITICAL", "F_LFA1_BUK"),
        ("XK03", "Display Vendor", "LOW", "F_LFA1_BUK"),
        ("FB01", "Post Document", "HIGH", "F_BKPF_BUK"),
        ("FB60", "Enter Vendor Invoice", "HIGH", "F_BKPF_BUK"),
        ("F-43", "Enter Vendor Invoice", "HIGH", "F_BKPF_BUK"),
        ("F110", "Automatic Payment Run", "CRITICAL", "F_REGUP"),
        ("ME21N", "Create Purchase Order", "MEDIUM", "M_BEST_BSA"),
        ("MIGO", "Goods Movement", "MEDIUM", "M_MSEG_BWA"),
        ("PA40", "Personnel Actions", "MEDIUM", "P_ORGIN"),
        ("PA30", "Maintain HR Master Data", "MEDIUM", "P_ORGIN"),
        ("PB10", "Applicant Master Data", "LOW", "P_ORGIN"),
        ("SU01", "User Maintenance", "CRITICAL", "S_USR_ADM"),
        ("SU10", "Mass User Change", "CRITICAL", "S_USR_ADM"),
        ("SM37", "Job Monitor", "MEDIUM", "S_BTCH_JOB"),
        ("FB03", "Display FI Document", "LOW", "F_BKPF_BUK"),
        ("SE16", "Data Browser / Table", "LOW", "S_TABU_DIS"),
    };

    public static readonly (string User, string Role)[] RoleAssignments =
    {
        ("USR_001", "ROLE_FI"), ("USR_001", "ROLE_MM"),
        ("USR_002", "ROLE_MM"),
        ("USR_003", "ROLE_HR"),
        ("USR_004", "ROLE_FI"), ("USR_004", "ROLE_AP"),
        ("USR_005", "ROLE_BASIS"),
        ("USR_006", "ROLE_AUDIT"),
        ("USR_007", "ROLE_FI"), ("USR_007", "ROLE_MM"),
        ("USR_008", "ROLE_MM"), ("USR_008", "ROLE_AP"),
        ("USR_009", "ROLE_FI"),
        ("USR_010", "ROLE_MM"), ("USR_010", "ROLE_FI"),
        ("USR_011", "ROLE_AP"),
        ("USR_012", "ROLE_HR"), ("USR_012", "ROLE_FI"),
    };

    public static readonly (string A, string B, string Type, string Description)[] SodRules =
    {
        ("XK01", "XK02", "Fraudulent Payment", "Create Vendor + Modify Vendor Bank Account"),
        ("SU01", "SU10", "Privilege Escalation", "Create User + Mass User Change"),
        ("FB01", "F110", "Financial Fraud", "Post Document + Automatic Payment Run"),
        ("ME21N", "XK01", "Procurement Fraud", "Create Purchase Order + Create Vendor"),
    };

    /// <summary>Fills an empty database with the sample data in one transaction.</summary>
    public static void Seed(Database db)
    {
        db.InTransaction(tx =>
        {
            foreach (var dept in Users.Select(u => u.Dept).Distinct().OrderBy(d => d, StringComparer.Ordinal))
                tx.Execute("INSERT INTO departments(name) VALUES (?)", dept);

            foreach (var u in Users)
                tx.Execute("INSERT INTO users(user_id, name, email, dept_id) " +
                           "VALUES (?,?,?,(SELECT dept_id FROM departments WHERE name = ?))",
                           u.Id, u.Name, u.Email, u.Dept);

            foreach (var (id, description) in AuthObjects)
                tx.Execute("INSERT INTO auth_objects VALUES (?,?)", id, description);

            foreach (var r in Roles)
                tx.Execute("INSERT INTO roles VALUES (?,?,?)", r.Id, r.Name, r.Sensitivity);

            foreach (var t in TCodes)
                tx.Execute("INSERT INTO tcodes VALUES (?,?,?,?)", t.Code, t.Name, t.Sensitivity, t.ObjectId);

            foreach (var r in Roles)
                foreach (var code in r.TCodes)
                    tx.Execute("INSERT INTO role_tcodes VALUES (?,?)", r.Id, code);

            foreach (var (user, role) in RoleAssignments)
                tx.Execute("INSERT INTO user_roles(user_id, role_id) VALUES (?,?)", user, role);

            foreach (var s in SodRules)
                tx.Execute("INSERT INTO sod_rules(tcode_a, tcode_b, risk_type, description) VALUES (?,?,?,?)",
                           s.A, s.B, s.Type, s.Description);

            // Seeding is not a user action, so it should not appear in the audit log.
            tx.Execute("DELETE FROM audit_log");
            return 0;
        });
    }
}
