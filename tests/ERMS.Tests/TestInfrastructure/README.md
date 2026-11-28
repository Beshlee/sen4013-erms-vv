# Ortak test altyapısı

Yeni testleri yazarken her dosyada `LeaveType()`, `CurrentUserMock()`, `CreateSut(...)`
gibi yardımcıları tekrar yazmak yerine bu klasördekileri kullanın. Mevcut testler
(eski 27 test ve `RequestStateTransitionTests`) olduğu gibi kalır; altyapı sadece yeni
testler içindir.

```csharp
using ERMS.Tests.TestInfrastructure;
using ERMS.Tests.TestInfrastructure.Builders;
```

## 30 saniyede

```csharp
[Fact]
[Trait("ID", "DT-01")]
public async Task ApproveAsync_ManagerOfOtherDepartment_ThrowsForbidden()
{
    // Arrange: hazır organizasyon + giriş yapan kullanıcı + test verisi
    var ctx = ErmsTestContext.WithStandardOrganization().LoginAs(TestData.OtherManagerId);
    var request = ctx.AddRequest(new RequestBuilder().By(TestData.EmployeeId).Pending());

    // Act
    var act = () => ctx.CreateApprovalService().ApproveAsync(request.Id, Dtos.Approve());

    // Assert
    await Assert.ThrowsAsync<ForbiddenAppException>(act);
    Assert.Equal(RequestStatus.Pending, request.Status);
    Assert.Equal(0, ctx.UnitOfWork.SaveChangesCalls);
}
```

## Neler var

| Dosya | Ne işe yarar |
|---|---|
| `ErmsTestContext` | Bir testin tüm sahte (in-memory) dünyası. Servisleri **gerçek validator'larla** kurar: `CreateRequestService()`, `CreateApprovalService()`, `CreateAttachmentService()`, `CreateCommentService()`, `CreateUserService()`, `CreateDepartmentService()`, `CreateRequestTypeService()` |
| `TestData` | Sabit ID'ler, tür adları ve tarihler + standart organizasyon (aşağıda) |
| `Builders/` | `UserBuilder`, `RequestBuilder`, `RequestTypeBuilder`, `DepartmentBuilder`, `AttachmentBuilder` |
| `Dtos` | Geçerli örnek DTO'lar. Record oldukları için tek alanı `with` ile değiştirin: `Dtos.CreateLeave() with { Title = new string('a', 201) }` |
| `TestFiles` | Dosya yükleme DTO'ları: `TestFiles.Upload("a.pdf", TestFiles.MaxUploadSize + 1)` |
| `Fakes/` | `FakeRepository<T>`, `FakeRequestQueryRepository`, `FakeUnitOfWork`, `FakeCurrentUser`, `FakeFileStorage`, `FakePasswordHasher` |

## Standart organizasyon

`ErmsTestContext.WithStandardOrganization()` şunları yükler:

```
Engineering (1)                          Finance (2)
├─ Manager       #20 (Manager)           ├─ OtherManager   #30 (Manager)
│  ├─ Employee   #10 (Employee)          │  └─ OtherEmployee #31 (Employee)
│  ├─ Colleague  #11 (Employee)          │
│  └─ InactiveEmployee #12 (pasif)       │
└─ Admin         #1  (Admin, yöneticisi yok)

Talep türleri: İzin #1, Masraf #2, Ekipman #3 (onay gerektirmez), Eski Tür #4 (pasif)
```

Kısayollar: `ctx.Employee`, `ctx.Manager`, `ctx.Colleague`, `ctx.OtherManager`,
`ctx.OtherEmployee`, `ctx.Admin`. Kimsenin sahip olmadığı ID'ler: `TestData.UnknownUserId`,
`TestData.UnknownId`.

## Sık kullanılanlar

```csharp
// Giriş
ctx.LoginAs(TestData.ManagerId);      // rol kullanıcıdan alınır
ctx.LoginAs(ctx.Admin);
ctx.Logout();                         // giriş yapılmamış kullanıcı

// Talepler
new RequestBuilder().Pending()                         // İzin, Employee #10
new RequestBuilder().AsExpense(amount: 0m).Draft()     // Masraf
new RequestBuilder().By(TestData.ColleagueId).Approved()
new RequestBuilder().WithDates(start, end).WithTitle("...")

// Kullanıcılar (standart organizasyon dışında biri gerekirse)
ctx.Users.Seed(new UserBuilder().WithId(50).AsManager().Inactive().Build());

// Ekler
ctx.AddAttachment(new AttachmentBuilder().ForRequest(request.Id), content: [1, 2, 3]);
TestFiles.Upload("scan.png", 5 * TestFiles.MB);               // doğru dosya imzasıyla
TestFiles.Upload("fake.pdf", validSignature: false);           // içerik uzantıyla uyuşmaz
TestFiles.WithContent("virus.pdf", [0x4D, 0x5A, 0x90, 0x00]);  // istediğin içerik

// Kontroller
ctx.Requests.Get(id) / ctx.Requests.Items
ctx.History.Added, ctx.Approvals.Added, ctx.Attachments.Added, ctx.Users.Added
ctx.UnitOfWork.SaveChangesCalls
ctx.FileStorage.Files
```

## Bilinmesi gerekenler

- **Her testte yeni bir context oluşturun.** Testler arasında paylaşmayın.
- **Değişiklik takibi yok.** Seed ettiğiniz nesneler servisle aynı nesnedir; servis bir alanı
  değiştirince SaveChanges çağrılmasa da değişiklik görünür. "Kaydedildi mi?" sorusu için
  `ctx.UnitOfWork.SaveChangesCalls` değerine bakın; hata durumunda 0 olmalı.
- **Sorgular bellekte çalışır.** `FakeRepository` büyük/küçük harfe duyarlıdır (SQL Server
  varsayılanı değildir). `FakeRequestQueryRepository` gerçek EF sorgusunun filtrelerini
  kopyalar ama gerçek SQL'i test etmez.
- **Altyapı testleri V&V test case'i değildir.** `TestInfrastructureSelfTests` altyapının
  kendisini doğrular, `Category=Infrastructure` etiketi taşır ve Sheets'e girilmez.
- **Coverage ölçerken altyapı testlerini hariç tutun**, çünkü onlar da servisleri çağırır:

  ```bash
  dotnet test tests/ERMS.Tests/ERMS.Tests.csproj --filter "Category!=Infrastructure" --collect:"XPlat Code Coverage"
  ```

  CI bunu zaten böyle yapıyor.
- Altyapıda değişiklik gerekiyorsa (yeni builder metodu, yeni sabit vb.) Kaan'a yazın ya da
  ayrı bir PR açın; kendi test PR'ınızın içinde değiştirmeyin.
