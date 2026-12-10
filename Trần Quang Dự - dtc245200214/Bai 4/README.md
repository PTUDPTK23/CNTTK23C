# Bai 4 - REST va GraphQL

## Muc tieu
Xay dung API GraphQL hoc tap cho EduSubmit bang ASP.NET Core Minimal API va mot console client. API dung mot diem cuoi `POST /graphql`; client chon cac truong can nhan.

## Chay ung dung
Can .NET 10 SDK.

Terminal 1:
```powershell
dotnet run --project src/Submission.GraphqlApi --urls http://localhost:5000
```
Terminal 2:
```powershell
dotnet run --project src/Submission.GraphqlClient -- http://localhost:5000
```
Co the mo `requests.http` bang REST Client trong VS Code.

## Thiet ke
1. **Truong theo man hinh:** danh sach sinh vien can `id`, `title`, `isOpen`; bang dieu khien giang vien can `id`, `title`, `dueDate`, `submissionCount`, `maxPoints`.
2. **Kieu va quan he:** `Assignment` co id, title, description, dueDate, isOpen, maxPoints va nhieu `Submission`; `Submission` co studentCode va status. Trong ban SDL, danh sach submissions co the khai bao `[Submission!]!`.
3. **Diem vao:** `Query.assignments`, duoc gui qua `POST /graphql` trong ban hoc tap nay.
4. **Resolver:** cac truong co san doc tu record; `dueDate` duoc dinh dang `yyyy-MM-dd`; `submissionCount` duoc tinh bang so phan tu trong danh sach submissions.
5. **Loi va gioi han:** query rong, khong dung dang ho tro, hay truong la se tra HTTP 400 kem `errors`; request thieu JSON Content-Type bi ASP.NET Core tu choi. Parser Regex chi ho tro tap truong don gian, chua phai GraphQL day du.

### SDL tham khao
```graphql
type Assignment {
  id: ID!
  title: String!
  description: String!
  dueDate: String!
  isOpen: Boolean!
  maxPoints: Int!
  submissionCount: Int!
  submissions: [Submission!]!
}
type Submission { studentCode: String!, status: String! }
type Query { assignments: [Assignment!]! }
```

## Giai thich
`Dictionary<string, object?>` cho phep tao moi hinh dang JSON theo danh sach field ma client yeu cau. Truong khong duoc hoi se khong xuat hien, thay vi bi tra ve voi gia tri null. Client doc `data` bang `JsonElement` vi moi query co the co tap truong khac nhau va khong co mot DTO co dinh phu hop cho tat ca.

EduSubmit nen giu REST cho cac thao tac tai nguyen ro rang va upload bai nop, dong thoi dung GraphQL cho man hinh tong hop can ghep nhieu du lieu hoac can cac tap truong linh hoat. GraphQL khong can thay the REST.

## Bang pha thu
| Thao tac | Du doan | Ket qua | Giai thich |
|---|---|---|---|
| `assignments { Title }` | 400 | 400, truong `Title` khong ho tro | Ten field phan biet hoa thuong. |
| Query rong | 400 | 400, `errors` thong bao query rong | Executor kiem tra dau vao truoc khi phan tich. |
| `assignments { id score }` | 400 | 400, truong `score` khong ho tro | Field phai nam trong danh sach schema thu gon. |
| GET `/graphql` | 405 | 405 Method Not Allowed | Chi anh xa POST cho endpoint GraphQL. |
| POST khong co Content-Type JSON | 415 | 415 Unsupported Media Type | Model binding can `application/json`. |

## Cau truc
- `src/Submission.GraphqlApi`: API, du lieu mau, executor.
- `src/Submission.GraphqlClient`: client gui hai query man hinh va mot query loi.
- `requests.http`: 8 ca thu API.
