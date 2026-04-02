- **Configuration:** INI-based config system  
- **Data Structures:** ObservableCollection, Dictionary  

---

# 🏁 Getting Started

## Prerequisites

- [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0)

---

## Installation & Run

```bash
git clone <your-repo-link>
cd ChatApplication
dotnet restore
dotnet run
---

📖 Usage
🧩 Steps:
Select protocol (UDP / TCP / ProtoActor)
Choose instance (Aysha / Muizz)
Click Start Server
Type message → Click Send
🔁 Communication Modes
Protocol	Description
UDP	Fast, connectionless messaging between devices
TCP	Reliable communication with connection handling
ProtoActor	Local actor-based messaging (demonstration of actor model)
🧠 System Architecture
UI (Avalonia)
   ↓
ViewModel (MVVM)
   ↓
Controller
   ↓
Protocol Layer (UDP / TCP / ProtoActor)
   ↓
Network / Actor System
⚠️ Notes
ProtoActor implementation is currently local (single instance)
Cross-device actor communication can be implemented using Proto.Remote (future work)
For real communication, ensure both devices are on the same network and using correct IPs
🔥 Future Enhancements
🌐 Remote ProtoActor (distributed system)
🔔 Unread message badges
✍️ Typing indicators
🎞️ Message animations
🔐 Authentication system
