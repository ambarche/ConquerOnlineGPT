using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.IO;
using System.Windows.Forms;
using Albetros.Core;
using Albetros.Core.Enum;

namespace Albetros.Game.Threads
{
  public class Broadcast
    {
      internal sealed class Entry
      {
          internal uint Id, Owner, Addition;
          internal string Name, Text;
      }

      private static uint lastId;
      private static DateTime next = DateTime.MinValue;

      // 5987 file 3CD49F clears on offset zero, then consumes 112-byte rows.
      // The other two tabs read local 2500 chat history (39C540, 127DA8, 1287E3).
      internal static IEnumerable<byte[]> Page(List<Entry> queue, uint owner, uint page)
      {
          var rows = queue.Select((item, index) => new { item, index })
              .Where(row => owner == 0 || row.item.Owner == owner)
              .Skip((int)Math.Min((long)page * 10, queue.Count)).Take(10).ToArray();
          for (int start = 0; start == 0 || start < rows.Length; start += 5)
          {
              int count = Math.Min(5, rows.Length - start);
              byte[] frame = new byte[12 + count * 112 + 8];
              using (var writer = new BinaryWriter(new MemoryStream(frame)))
              {
                  writer.Write((ushort)(frame.Length - 8));
                  writer.Write((ushort)2051);
                  writer.Write(page);
                  writer.Write((ushort)start);
                  writer.Write((ushort)count);
                  for (int i = 0; i < count; i++)
                  {
                      var row = rows[start + i];
                      int at = 12 + i * 112;
                      writer.BaseStream.Position = at;
                      writer.Write(row.item.Id);
                      writer.Write(row.index);
                      writer.Write(row.item.Owner);
                      WriteField(writer, row.item.Name, 16);
                      writer.BaseStream.Position = at + 28;
                      writer.Write(row.item.Addition);
                      WriteField(writer, row.item.Text, 80);
                  }
              }
              yield return frame;
          }
      }

      private static void WriteField(BinaryWriter writer, string text, int width)
      {
          byte[] bytes = Encoding.Default.GetBytes(text);
          writer.Write(bytes, 0, Math.Min(bytes.Length, width));
      }

      internal static void Handle(Player user, byte[] packet)
      {
          if (packet.Length < 20 || BitConverter.ToUInt16(packet, 0) != packet.Length - 8) return;
          int action = packet[4];
          uint param = BitConverter.ToUInt32(packet, 8);
          var queue = Kernel.Broadcasts;
          if (action == 1 || action == 2)
          {
              byte[][] frames;
              int wait;
              lock (queue)
              {
                  frames = Page(queue, action == 2 ? user.UID : 0u, param).ToArray();
                  wait = SecondsUntilFirst();
              }
              foreach (byte[] frame in frames) user.Send(frame);
              // 2051 has no countdown field. Keep the CP addition intact and show
              // estimates for the displayed positions in a private system line.
              var times = new List<string>();
              foreach (byte[] frame in frames)
                  for (int i = 0; i < frame[10]; i++)
                  {
                      int index = BitConverter.ToInt32(frame, 16 + i * 112);
                      times.Add("#" + (index + 1) + " " + (wait + index * 60) + "s");
                  }
              if (times.Count != 0) user.SendSystemMsg("Estimated broadcast wait: " + string.Join(", ", times.ToArray()));
              return;
          }
          if (action < 3 || action > 5) return;
          if (user.Level < 50) { user.SendSystemMsg("Broadcast requires level 50."); return; }
          string text = null;
          if (action == 3)
          {
              if (packet.Length < 22 || packet[12] != 1 || packet[13] > packet.Length - 22) return;
              if (packet[13] > 80) { user.SendSystemMsg("Broadcast messages can be at most 80 bytes."); return; }
              text = Encoding.Default.GetString(packet, 14, packet[13]);
              if (string.IsNullOrWhiteSpace(text) || text.Contains("\0"))
              { user.SendSystemMsg("Enter a broadcast message."); return; }
          }

          int position, seconds;
          uint cost = action == 4 ? 15u : 5u;
          lock (queue)
          {
              int old = action == 3 ? queue.Count : queue.FindIndex(x => x.Id == param && x.Owner == user.UID);
              if (old <= 0 && action != 3)
              { user.SendSystemMsg(old == 0 ? "Your broadcast is already first." : "That broadcast is not pending for you."); return; }
              if (user.CP < cost) { user.SendSystemMsg("You need {0} CPs for this broadcast.", cost); return; }
              position = action == 3 ? old : action == 4 ? 0 : Math.Max(0, old - 5);
              var entry = action == 3 ? new Entry { Id = ++lastId, Owner = user.UID, Name = user.Name, Text = text } : queue[old];
              user.CP -= cost;
              if (action != 3)
              {
                  queue.RemoveAt(old);
                  entry.Addition += cost;
              }
              queue.Insert(position, entry);
              seconds = position * 60 + SecondsUntilFirst();
          }
          // 383600 dispatches on the low byte, 3836D1 reads the one-based rank at +8.
          byte[] reply = new byte[15 + 8];
          reply[0] = 15;
          reply[2] = 2;
          reply[3] = 8;
          reply[4] = (byte)action;
          BitConverter.GetBytes(position + 1).CopyTo(reply, 8);
          user.Send(reply);
          user.SendSystemMsg("Broadcast position {0}, about {1} seconds left.", position + 1, seconds);
      }

      private static int SecondsUntilFirst()
      {
          return (int)Math.Ceiling(Math.Max(0, (next - DateTime.Now).TotalSeconds));
      }

      public void Run()
      {
          while (true)
          {
                if (!Kernel.TryEnterWorldActivity()) break;
              try
              {
                  Entry due = null;
                  lock (Kernel.Broadcasts)
                  {
                      if (Kernel.Broadcasts.Count > 0 && DateTime.Now > next)
                      {
                          due = Kernel.Broadcasts[0];
                          Kernel.Broadcasts.RemoveAt(0);
                          next = DateTime.Now.AddMinutes(1);
                      }
                  }
                  if (due != null)
                      Kernel.SendToServer(new Packet.TalkPacket(ChatType.BroadcastMessage, due.Text) { Speaker = due.Name });

                  if (DateTime.Now.Minute % 15 == 0 && DateTime.Now.Second < 2)
                  {
                      DisplaySystemMsg();
                  }
              }

              catch { }
              finally { Kernel.ExitWorldActivity(); }
              Thread.Sleep(2000);
          }
      }
      public static void DisplaySystemMsg()
      {
          try
          {
              if (Kernel.Clients.Count > 0)
              {
                  lock (Kernel.Clients)
                  {
                      foreach (var user in Kernel.Clients.Values)
                      {
                          user.SendMessage("SYSTEM", "ALLUSERS", Kernel.AnnouncementMessage[Kernel.RandomNext(Kernel.AnnouncementMessage.Count)]. Text, 0xffffff, Core.Enum.ChatType.Service);
                      }
                  }
              }
          }
          catch { }
      }
    }
}
