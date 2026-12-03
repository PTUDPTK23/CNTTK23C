# Bai4 - EduSubmit GraphQL

**Họ tên:** Đặng Hoàng Anh\
**MSSV:** dtc245200360\
**Môn:** Phát triển ứng dụng phân tán (TS. Dương Thu Mây)\
**Bài:** Bài 4 -- REST và GraphQL

------------------------------------------------------------------------

## 1. Mục tiêu

-   Nhận biết ba hạn chế thường gặp khi thiết kế API REST: truy xuất
    thừa dữ liệu (over-fetching), truy xuất thiếu dữ liệu
    (under-fetching) và số lượng endpoint tăng theo nhu cầu màn hình.
-   Tìm hiểu cách GraphQL cho phép máy khách chỉ định các trường dữ liệu
    cần nhận thông qua truy vấn.
-   Tự xây dựng một máy chủ GraphQL tối giản bằng ASP.NET Core Minimal
    API, không sử dụng thư viện GraphQL bên ngoài.
-   Xây dựng máy khách C# dùng `HttpClient` để gửi truy vấn cho hai màn
    hình: danh sách bài tập của sinh viên và bảng điều khiển của giảng
    viên.
-   Kiểm tra phản hồi hợp lệ, phản hồi lỗi và so sánh kích thước phản
    hồi REST với GraphQL.
-   Hoàn thành BT1: bổ sung trường `maxPoints` cho bài tập.

> **Lưu ý:** Đây là bộ thực thi GraphQL mô phỏng phục vụ mục đích học
> tập. Bộ phân tích truy vấn dùng Regex, không phải parser GraphQL đầy
> đủ.

## 2. Cấu trúc thư mục

``` text
GraphqlSubmissionSystem/
├── GraphqlSubmissionSystem.slnx
├── requests.http
├── README.md
├── .gitignore
├── images/
│   └── .gitkeep
└── src/
    ├── Submission.GraphqlApi/
    │   ├── Submission.GraphqlApi.csproj
    │   ├── Program.cs
    │   ├── SimpleGraphqlExecutor.cs
    │   └── Properties/
    │       └── launchSettings.json
    └── Submission.GraphqlClient/
        ├── Submission.GraphqlClient.csproj
        └── Program.cs
```

  ---------------------------------------------------------------------------
  Thành phần                              Chức năng
  --------------------------------------- -----------------------------------
  `Submission.GraphqlApi/Program.cs`      Khởi tạo dữ liệu mẫu, ánh xạ các
                                          endpoint và nhận yêu cầu GraphQL

  `SimpleGraphqlExecutor.cs`              Đọc truy vấn, kiểm tra trường và
                                          tạo dữ liệu phản hồi

  `Submission.GraphqlClient/Program.cs`   Gửi truy vấn, hiển thị dữ liệu, xử
                                          lý lỗi và đo kích thước phản hồi

  `requests.http`                         16 ca kiểm thử thủ công bằng REST
                                          Client

  `images/`                               Lưu ảnh chụp màn hình minh chứng
  ---------------------------------------------------------------------------

## 3. Công nghệ sử dụng

  -----------------------------------------------------------------------
  Công nghệ                           Vai trò
  ----------------------------------- -----------------------------------
  .NET 10 SDK, C# 14                  Nền tảng chạy hai project

  ASP.NET Core Minimal API            Xây dựng HTTP API bằng `MapGet` và
                                      `MapPost`

  `System.Text.Json`                  Tuần tự hóa và đọc dữ liệu JSON

  `HttpClient`                        Gửi yêu cầu HTTP từ máy khách

  `Regex`                             Nhận diện phần
                                      `assignments { ... }` trong truy
                                      vấn mẫu

  VS Code -- REST Client              Gửi các yêu cầu được khai báo trong
                                      `requests.http`
  -----------------------------------------------------------------------

Dự án không khai báo gói NuGet bên ngoài. Các project sử dụng `net10.0`.

## 4. Cài đặt và chạy chương trình

### 4.1. Yêu cầu

-   Cài đặt .NET 10 SDK.
-   Visual Studio Code.
-   Extension **REST Client** trong VS Code nếu muốn chạy các ca trong
    `requests.http`.

Kiểm tra SDK:

``` powershell
dotnet --version
```

### 4.2. Khôi phục và biên dịch

Mở terminal tại thư mục `GraphqlSubmissionSystem`:

``` powershell
dotnet restore
dotnet build
```

Kết quả mong đợi khi biên dịch thành công:

``` text
Build succeeded.
    0 Warning(s)
    0 Error(s)
```

### 4.3. Chạy máy chủ GraphQL

Mở **Terminal 1**:

``` powershell
dotnet run --project src/Submission.GraphqlApi --urls http://localhost:5000
```

Máy chủ sử dụng địa chỉ:

``` text
http://localhost:5000
```

Nếu cổng 5000 đang được sử dụng bởi chương trình khác, hãy dừng chương
trình đó trước khi chạy máy chủ.

### 4.4. Chạy máy khách

Giữ máy chủ hoạt động và mở **Terminal 2** tại thư mục dự án:

``` powershell
dotnet run --project src/Submission.GraphqlClient -- http://localhost:5000
```

Máy khách thực hiện lần lượt:

1.  Gửi truy vấn rút gọn cho danh sách bài tập.
2.  Gửi truy vấn cho bảng điều khiển giảng viên.
3.  Gửi truy vấn có trường không được hỗ trợ để kiểm tra lỗi.
4.  Gửi yêu cầu REST và GraphQL để đo kích thước nội dung phản hồi.

Nếu không kết nối được máy chủ, chương trình bắt `HttpRequestException`,
in thông báo và đặt mã thoát khác 0 thay vì để lỗi không được xử lý.

### 4.5. Kiểm thử bằng REST Client

1.  Mở file `requests.http` bằng VS Code.
2.  Đảm bảo máy chủ đang chạy.
3.  Nhấn **Send Request** phía trên từng yêu cầu.
4.  Đối chiếu HTTP status và nội dung phản hồi với phần mô tả của từng
    ca.
5.  Ghi kết quả thực tế vào bảng kiểm thử ở mục 10.

## 5. Các endpoint và chức năng

  -----------------------------------------------------------------------
  HTTP method             Endpoint                Chức năng
  ----------------------- ----------------------- -----------------------
  `GET`                   `/`                     Trả về thông tin dịch
                                                  vụ và đường dẫn GraphQL

  `POST`                  `/graphql`              Nhận truy vấn GraphQL
                                                  trong JSON body

  `GET`                   `/api/assignments`      Trả dữ liệu bài tập
                                                  theo kiểu REST để so
                                                  sánh kích thước phản
                                                  hồi
  -----------------------------------------------------------------------

Ví dụ phản hồi tại `GET /`:

``` json
{
  "service": "GraphqlSubmissionApi",
  "graphqlEndpoint": "/graphql"
}
```

Ví dụ nội dung yêu cầu `POST /graphql`:

``` json
{
  "query": "query { assignments { id title isOpen } }"
}
```

`/graphql` là endpoint GraphQL duy nhất của dự án. Endpoint REST
`/api/assignments` được giữ lại nhằm phục vụ việc so sánh, không phải
endpoint GraphQL thứ hai.

### 5.1. Quy trình xử lý truy vấn

Trong `SimpleGraphqlExecutor.Execute`, truy vấn được xử lý qua bốn nấc
chính sau khi máy chủ nhận request:

1.  **Kiểm tra truy vấn rỗng:** nếu `query` là `null`, rỗng hoặc chỉ
    chứa khoảng trắng, trả lỗi.
2.  **Phân tích cấu trúc:** dùng Regex tìm phần `assignments { ... }`.
    Nếu không tìm thấy cấu trúc phù hợp, trả lỗi.
3.  **Kiểm tra tên trường:** đối chiếu các trường được yêu cầu với
    `SupportedAssignmentFields`. Việc so sánh tên trường phân biệt chữ
    hoa và chữ thường.
4.  **Phân giải dữ liệu:** gọi `ShapeAssignment` để chỉ tạo các khóa mà
    máy khách yêu cầu, sau đó trả về `data`.

  ------------------------------------------------------------------------------------------------------------------
  Trường hợp                               HTTP status Nội dung lỗi
  ----------------------- ---------------------------- -------------------------------------------------------------
  Truy vấn rỗng                                    400 `Truy van GraphQL khong duoc rong.`

  Không tìm thấy cấu trúc                          400 `Truy van can co dang: query { assignments { id title } }.`
  `assignments { ... }`                                

  Có trường không hỗ trợ                           400 `Truong khong ho tro: <tên trường>.`

  Truy vấn hợp lệ                                  200 Dữ liệu nằm trong `data`
  ------------------------------------------------------------------------------------------------------------------

Phản hồi lỗi có `data: null` và mảng `errors`. Thuộc tính `HasErrors`
trong C# được gắn `[JsonIgnore]`, do đó không xuất hiện thành khóa
`hasErrors` trong JSON.

### 5.2. Các trường dữ liệu được hỗ trợ

  -----------------------------------------------------------------------
  Trường                  Kiểu dữ liệu            Ý nghĩa
  ----------------------- ----------------------- -----------------------
  `id`                    `ID!`                   Mã bài tập

  `title`                 `String!`               Tiêu đề bài tập

  `description`           `String`                Mô tả bài tập

  `dueDate`               `String`                Hạn nộp, định dạng
                                                  `yyyy-MM-dd`

  `isOpen`                `Boolean!`              Trạng thái mở bài tập

  `maxPoints`             `Int!`                  Điểm tối đa của bài tập
                                                  (BT1)

  `submissionCount`       `Int!`                  Số lượt nộp, tính từ
                                                  `Submissions.Count`
  -----------------------------------------------------------------------

### 5.3. Lược đồ GraphQL tương ứng

Đây là lược đồ mô tả hợp đồng dữ liệu mà chương trình mô phỏng; dự án
không dùng SDL parser để nạp lược đồ này.

``` graphql
type Assignment {
  id: ID!
  title: String!
  description: String
  dueDate: String
  isOpen: Boolean!
  maxPoints: Int!
  submissionCount: Int!
}

type Query {
  assignments: [Assignment!]!
}
```

## 6. Thiết kế và giải thích

### 6.1. Hai màn hình cần dữ liệu gì?

**Màn hình danh sách bài tập dành cho sinh viên:**

``` graphql
query {
  assignments {
    id
    title
    isOpen
  }
}
```

Màn hình chỉ cần mã bài tập, tiêu đề và trạng thái mở bài tập.

**Bảng điều khiển dành cho giảng viên:**

``` graphql
query {
  assignments {
    id
    title
    dueDate
    submissionCount
  }
}
```

Màn hình cần mã bài tập, tiêu đề, hạn nộp và số lượt nộp.

Hai truy vấn được gửi đến cùng `POST /graphql`; máy khách thay đổi tập
trường cần nhận thay vì phải gọi hai endpoint riêng.

### 6.2. Kiểu dữ liệu và quan hệ

-   `Assignment` đại diện cho một bài tập.
-   `Submission` đại diện cho một lượt nộp, gồm `StudentCode` và
    `Status`.
-   Một `Assignment` có danh sách nhiều `Submission`.
-   `submissionCount` không được lưu thành thuộc tính riêng trong dữ
    liệu mẫu mà được tính bằng `assignment.Submissions.Count`.

### 6.3. Bộ phân giải (resolver)

Trong `ShapeAssignment`, chương trình duyệt qua danh sách trường được
yêu cầu và dùng `switch` để lấy giá trị tương ứng:

-   `id`, `title`, `description`, `isOpen`, `maxPoints`: lấy từ thuộc
    tính của đối tượng `Assignment`.
-   `dueDate`: chuyển `DateOnly` thành chuỗi theo định dạng
    `yyyy-MM-dd`.
-   `submissionCount`: đếm số phần tử trong danh sách `Submissions`.

Các trường không được yêu cầu sẽ không được thêm vào `Dictionary`, vì
vậy chúng không xuất hiện trong JSON trả về.

### 6.4. Vì sao sử dụng Dictionary và JsonElement?

-   **`Dictionary<string, object?>` ở máy chủ:** hình dạng phản hồi thay
    đổi theo từng truy vấn. Dictionary cho phép chỉ thêm các trường được
    yêu cầu, thay vì phải tạo một DTO cố định cho mọi màn hình.
-   **`JsonElement` ở máy khách:** dữ liệu JSON nhận được có thể thay
    đổi tùy truy vấn. `JsonElement` cho phép đọc và hiển thị JSON mà
    không cần định nghĩa một kiểu DTO riêng cho từng hình dạng phản hồi.

## 7. So sánh REST và GraphQL

  -----------------------------------------------------------------------
  Tiêu chí                REST                    GraphQL
  ----------------------- ----------------------- -----------------------
  Endpoint                Thường có nhiều         Có thể gom truy vấn vào
                          endpoint theo tài       một endpoint GraphQL
                          nguyên/chức năng        

  Hình dạng dữ liệu       Do endpoint quy định    Máy khách chỉ định
                                                  trường cần nhận

  Truy xuất thừa          Có thể xảy ra khi       Có thể hạn chế bằng
                          endpoint trả nhiều      cách chỉ yêu cầu trường
                          trường hơn nhu cầu      cần thiết

  Truy xuất thiếu         Có thể cần gọi thêm     Có thể yêu cầu nhiều
                          endpoint                trường trong một truy
                                                  vấn

  Bộ nhớ đệm HTTP         Có thể tận dụng cơ chế  Với POST, thường cần
                          cache HTTP thông dụng   chiến lược cache phù
                                                  hợp

  Độ phức tạp             Dễ tiếp cận với mô hình Cần hiểu schema, query
                          tài nguyên HTTP         và resolver
  -----------------------------------------------------------------------

### Lựa chọn cho EduSubmit

Có thể kết hợp cả REST và GraphQL thay vì xem hai cách tiếp cận là loại
trừ lẫn nhau:

-   REST phù hợp với các thao tác tài nguyên có hợp đồng rõ ràng.
-   GraphQL phù hợp với màn hình tổng hợp có nhu cầu trường dữ liệu khác
    nhau.

Trong phạm vi bài thực hành này, GraphQL được dùng để đọc danh sách bài
tập theo nhu cầu của từng màn hình; REST `/api/assignments` được dùng
làm mốc so sánh dữ liệu.

## 8. BT1 -- Bổ sung trường maxPoints

Trường `maxPoints` được bổ sung vào các phần sau:

1.  Record `Assignment` trong `Program.cs`.
2.  Dữ liệu mẫu của ba bài tập.
3.  Danh sách `SupportedAssignmentFields` trong
    `SimpleGraphqlExecutor.cs`.
4.  Nhánh xử lý `maxPoints` trong `ShapeAssignment`.
5.  Truy vấn kiểm thử số 4 trong `requests.http`.

Truy vấn kiểm tra:

``` graphql
query {
  assignments {
    id
    title
    maxPoints
  }
}
```

Kết quả mong đợi: HTTP 200; mỗi phần tử trong `assignments` có các
trường `id`, `title`, `maxPoints`.

## 9. Kết quả chạy và ảnh minh chứng

Lưu ảnh chụp màn hình vào thư mục `images/` của dự án. Sau khi đã có ảnh
đúng tên, bỏ dấu chú thích HTML ở dòng Markdown tương ứng để hiển thị
ảnh.

### 9.1. Kết quả máy khách

Ảnh cần thể hiện ba phần: truy vấn danh sách sinh viên, truy vấn bảng
điều khiển giảng viên, truy vấn có trường không hỗ trợ; đồng thời có kết
quả so sánh byte.

```{=html}
<!-- ![Kết quả chạy máy khách](images/ket-qua-may-khach.png) -->
```
### 9.2. Máy chủ đang hoạt động

```{=html}
<!-- ![Máy chủ GraphQL đang chạy](images/may-chu.png) -->
```
### 9.3. Kiểm thử bằng REST Client

Ảnh nên thể hiện một số phản hồi thành công và lỗi, ví dụ HTTP 200, 400,
405 và 415.

```{=html}
<!-- ![Kiểm thử requests.http](images/requests-http.png) -->
```
### 9.4. Bảng so sánh kích thước phản hồi

Chạy máy chủ và máy khách, lấy đúng số byte mà chương trình in ra rồi
điền vào bảng. Không điền số ước lượng.

  -----------------------------------------------------------------------
  Nội dung phản hồi                                            Kích thước
  ------------------------------ ----------------------------------------
  REST `GET /api/assignments`              **Chưa đo -- điền số thực tế**
  (đầy đủ dữ liệu, gồm           
  `submissions`)                 

  GraphQL `POST /graphql` (`id`,           **Chưa đo -- điền số thực tế**
  `title`, `isOpen`)             

  GraphQL nhẹ hơn                        **Chưa tính -- điền sau khi đo**
  -----------------------------------------------------------------------

Công thức tính phần trăm GraphQL nhẹ hơn:

\[ `\text{Tỷ lệ nhẹ hơn}`{=tex} =
`\frac{\text{REST bytes} - \text{GraphQL bytes}}`{=tex}
{`\text{REST bytes}`{=tex}} `\times 100`{=tex}% \]

**Nhận xét:** REST trả về đầy đủ các trường của bài tập, bao gồm cả danh
sách `submissions`, trong khi truy vấn GraphQL cho màn hình sinh viên
chỉ yêu cầu `id`, `title`, `isOpen`. Vì vậy, GraphQL có thể giảm lượng
dữ liệu không cần thiết. Mức chênh lệch cụ thể cần căn cứ vào số byte đo
được khi chạy chương trình.

> Chương trình hiện đo số byte của nội dung response bằng
> `ReadAsByteArrayAsync().Length`; đây là kích thước body nhận được,
> không phải tổng kích thước toàn bộ gói tin trên mạng.

## 10. Kiểm thử và phá thử

Các ca dưới đây được khai báo trong `requests.http`. Cột kết quả thực tế
cần được điền sau khi gửi request đến máy chủ; không coi kết quả dự đoán
là kết quả đã chạy.

  --------------------------------------------------------------------------------------------
                     Ca Nội dung kiểm thử                    Kết quả dự kiến  Kết quả thực tế
                                                             theo mã nguồn    
  --------------------- ------------------------------------ ---------------- ----------------
                      1 `GET /`                              200 -- thông tin Chưa chạy
                                                             dịch vụ          

                      2 Truy vấn `id title isOpen`           200 -- trả ba    Chưa chạy
                                                             trường được hỏi  

                      3 Truy vấn                             200 -- có trường Chưa chạy
                        `id title dueDate submissionCount`   đếm lượt nộp     

                      4 Truy vấn `id title maxPoints`        200 -- kiểm tra  Chưa chạy
                                                             BT1              

                      5 Truy vấn tất cả bảy trường           200 -- trả đủ    Chưa chạy
                                                             các trường hỗ    
                                                             trợ              

                      6 Yêu cầu trường `score`               400 -- trường    Chưa chạy
                                                             không hỗ trợ     

                      7 Truy vấn rỗng                        400 -- truy vấn  Chưa chạy
                                                             không được rỗng  

                      8 Yêu cầu `Title` viết hoa             400 -- tên       Chưa chạy
                                                             trường phân biệt 
                                                             hoa thường       

                      9 POST không có `Content-Type` phù hợp Dự kiến 415      Chưa chạy

                     10 GET `/graphql`                       405 -- chỉ ánh   Chưa chạy
                                                             xạ POST          

                     11 JSON dùng khóa `q` thay vì `query`   400 -- `Query`   Chưa chạy
                                                             nhận null        

                     12 Lặp trường `id id title`             200 --           Chưa chạy
                                                             `Distinct` loại  
                                                             trường trùng     

                     13 Truy vấn lồng                        400 -- Regex     Chưa chạy
                        `submissions { status }`             không hỗ trợ cấu 
                                                             trúc lồng        

                     14 Truy vấn có argument                 400 -- không     Chưa chạy
                        `assignment(id: 1)`                  khớp cấu trúc    
                                                             đang hỗ trợ      

                     15 Truy vấn thêm trường gốc `banana`    Dự kiến 200;     Chưa chạy
                                                             Regex tìm phần   
                                                             `assignments` và 
                                                             bỏ qua phần      
                                                             không xử lý      

                     16 GET `/api/assignments`               200 -- dữ liệu   Chưa chạy
                                                             REST đầy đủ để   
                                                             so sánh          
  --------------------------------------------------------------------------------------------

### Một số trường hợp cần giải thích

-   **Ca 8 -- sai chữ hoa/chữ thường:** Regex tìm phần truy vấn không
    phân biệt hoa thường, nhưng tên trường sau khi tách được so sánh với
    danh sách hỗ trợ bằng `StringComparer.Ordinal`. Do đó `Title` không
    giống `title`.
-   **Ca 12 -- trường trùng:** `Distinct(StringComparer.Ordinal)` loại
    bỏ tên trường trùng trước khi tạo phản hồi.
-   **Ca 13 và 14 -- giới hạn parser:** bộ phân tích chỉ xử lý cấu trúc
    đơn giản `assignments { ... }`, không hỗ trợ truy vấn lồng hoặc
    argument.
-   **Ca 15 -- trường gốc không được xử lý:** Regex chỉ tìm phần
    `assignments { ... }`; đây là hành vi giới hạn của bản mô phỏng,
    không phải cách xác thực truy vấn của một máy chủ GraphQL đầy đủ.
-   **Ca 9 -- Content-Type:** endpoint nhận model từ JSON body; cần đối
    chiếu status thực tế trên môi trường chạy vì phản hồi còn phụ thuộc
    pipeline ASP.NET Core.

## 11. Giới hạn của chương trình

Đây là bản mô phỏng phục vụ học tập, không phải máy chủ GraphQL hoàn
chỉnh.

-   Dùng Regex để đọc truy vấn thay vì parser GraphQL.
-   Chưa hỗ trợ truy vấn lồng, argument, variable, alias, mutation và
    fragment.
-   Chưa thực hiện đầy đủ quy trình validation theo đặc tả GraphQL.
-   Mảng `errors` hiện chứa chuỗi thông báo đơn giản, chưa phải cấu trúc
    lỗi đầy đủ có `message`, `locations`, `path`.
-   Dữ liệu mẫu được lưu trong bộ nhớ; khởi động lại máy chủ sẽ tạo lại
    dữ liệu mẫu.
-   Endpoint REST chỉ phục vụ đối chiếu kích thước phản hồi trong bài
    thực hành.

Trong ứng dụng thực tế, có thể sử dụng thư viện như Hot Chocolate hoặc
GraphQL.NET để triển khai parser, schema và resolver đầy đủ hơn.

## 12. Git và nộp bài

Theo quy ước bài tập: đặt dự án trong thư mục `Bai4` của repository lớp
(bản fork cá nhân), có ít nhất 8 commit theo từng bước, không đưa thư
mục `bin/`, `obj/` lên Git và chỉ chỉnh sửa thư mục bài làm của mình.

### 12.1. Fork và clone repository

Fork repository lớp trên GitHub, sau đó clone bản fork của cá nhân:

``` powershell
git clone https://github.com/<tai-khoan-cua-em>/<ten-repo-lop>.git
cd <ten-repo-lop>
git checkout -b bai4
```

Đặt dự án vào đúng cấu trúc thư mục theo yêu cầu của lớp, ví dụ:

``` text
<Họ tên - MSSV>/Bai4/GraphqlSubmissionSystem/
```

### 12.2. Kế hoạch commit

  --------------------------------------------------------------------------------------------------------
                     \# Nội dung            Kiểm tra         Thông điệp commit gợi ý
  --------------------- ------------------- ---------------- ---------------------------------------------
                      1 Tạo solution, hai   Build thành công `Bai4 - B1: tao GraphqlSubmissionSystem`
                        project và                           
                        `.gitignore`                         

                      2 Tạo `Assignment`,   Build thành công `Bai4 - B2: du lieu mau`
                        `Submission` và dữ                   
                        liệu mẫu                             

                      3 Ánh xạ endpoint và  `GET /` trả 200  `Bai4 - B3: diem cuoi /graphql`
                        khởi tạo executor                    

                      4 Phân tích truy vấn  Trường lạ trả    `Bai4 - B4: kiem tra truong`
                        và kiểm tra trường  400              

                      5 Cài đặt resolver và Các truy vấn hợp `Bai4 - B5: resolver`
                        `submissionCount`   lệ trả đúng      
                                            trường           

                      6 Bổ sung `maxPoints` Ca kiểm thử BT1  `Bai4 - BT1: them truong maxPoints`
                                            trả 200          

                      7 Xây dựng máy khách  Hiển thị hai kết `Bai4 - B6: may khach`
                        và ba truy vấn      quả và một lỗi   

                      8 Đo kích thước REST  In được số byte  `Bai4 - B7: do byte REST va GraphQL`
                        và GraphQL                           

                      9 Hoàn thiện          Kiểm tra lại     `Bai4 - B8: requests.http, pha thu, README`
                        requests, kiểm thử, trước khi nộp    
                        README và ảnh                        
  --------------------------------------------------------------------------------------------------------

Ví dụ tạo commit:

``` powershell
git add .
git status
git commit -m "Bai4 - B1: tao GraphqlSubmissionSystem"
```

Kiểm tra trước khi push:

``` powershell
git log --oneline
git ls-files | Select-String "(^|/)(bin|obj)/"
git diff --name-only origin/main...HEAD
```

-   `git log --oneline`: kiểm tra có ít nhất 8 commit theo yêu cầu.
-   Lệnh `git ls-files ...`: không được hiển thị file nằm trong `bin/`
    hoặc `obj/`.
-   Lệnh `git diff ...`: kiểm tra chỉ có file thuộc thư mục bài làm của
    mình được thay đổi.

Nếu đã lỡ đưa `bin/` hoặc `obj/` vào Git, có thể bỏ chúng khỏi danh sách
theo dõi:

``` powershell
git rm -r --cached "**/bin" "**/obj"
git commit -m "Bai4: go bin va obj khoi Git"
```

### 12.3. Push và tạo Pull Request

``` powershell
git push -u origin bai4
```

Trên GitHub:

1.  Mở repository fork cá nhân.
2.  Chọn **Compare & pull request**.
3.  Chọn base repository là repository lớp, nhánh `main`.
4.  Chọn compare là nhánh `bai4` của bản fork.
5.  Đặt tiêu đề Pull Request theo mẫu giảng viên yêu cầu:

``` text
Bai4 - MSSV - Họ tên
```

6.  Mở **Files changed**, kiểm tra phạm vi file thay đổi.
7.  Chọn **Create pull request**.

## 13. Checklist trước khi nộp

-   [ ] `dotnet restore` chạy thành công.
-   [ ] `dotnet build` thành công, không có lỗi.
-   [ ] Máy chủ chạy được tại `http://localhost:5000`.
-   [ ] Máy khách hiển thị được hai truy vấn hợp lệ và một truy vấn lỗi.
-   [ ] Trường `maxPoints` hoạt động.
-   [ ] Đã chạy và ghi kết quả thực tế cho các ca kiểm thử cần thiết.
-   [ ] Đã đo và điền số byte REST/GraphQL.
-   [ ] Đã thêm ảnh minh chứng vào `images/` và bật các dòng ảnh trong
    README.
-   [ ] Có ít nhất 8 commit theo yêu cầu.
-   [ ] Không commit thư mục `bin/`, `obj/`.
-   [ ] Pull Request chỉ chứa các file thuộc phạm vi bài làm.
