using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;

static partial class Patch {
    const string Build = "27021442";
    public const string SteamLaunch = "steam://rungameid/3224600";
    sealed class FileChange {
        public string RelativePath, GamePath, BackupPath, StagedPath;
        public byte[] Original, Translated;
        public bool NeedsChange;
    }

    static bool HasOriginal(string path, FileChange change) {
        return Matches(path, change.Original);
    }

    static void Render(BinaryReader recipe, FileChange change, int operations, byte[] buffer, Stream output) {
        using (var source = new BinaryReader(File.OpenRead(change.GamePath))) {
            for (int i = 0; i < operations; i++) {
                switch (recipe.ReadByte()) {
                    case 0:
                        source.BaseStream.Position = recipe.ReadInt64();
                        Copy(source.BaseStream, output, recipe.ReadInt32(), buffer);
                        break;
                    case 1:
                        var raw = Raw(recipe, source);
                        output.Write(raw, 0, raw.Length);
                        break;
                    case 2:
                        var delta = Apply(Raw(recipe, source), Bytes(recipe, recipe.ReadInt32()));
                        output.Write(delta, 0, delta.Length);
                        break;
                    case 3:
                        var literal = Bytes(recipe, recipe.ReadInt32());
                        output.Write(literal, 0, literal.Length);
                        break;
                    default:
                        throw new InvalidDataException("Operação desconhecida no pacote de tradução.");
                }
            }
        }
    }

    static void Skip(BinaryReader reader, int operations) {
        for (int i = 0; i < operations; i++) {
            switch (reader.ReadByte()) {
                case 0:
                    reader.ReadInt64();
                    reader.ReadInt32();
                    break;
                case 1:
                    Bytes(reader, checked(reader.ReadInt32() * 28));
                    break;
                case 2:
                    Bytes(reader, checked(reader.ReadInt32() * 28));
                    Bytes(reader, reader.ReadInt32());
                    break;
                case 3:
                    Bytes(reader, reader.ReadInt32());
                    break;
                default:
                    throw new InvalidDataException("Operação desconhecida no pacote de tradução.");
            }
        }
    }

    static void RequireGameClosed() {
        var running = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Game));
        foreach (var process in running) process.Dispose();
        if (running.Length != 0) throw new IOException("Feche Am I Nima antes de continuar.");
    }

    public static int ApplyInPlace(string gameRoot, bool restore, Action<string> progress) {
        if (String.IsNullOrWhiteSpace(gameRoot) || !File.Exists(Path.Combine(gameRoot, Game)))
            throw new IOException("Selecione a pasta do jogo na Steam, onde está Am I Nima.exe.");
        if (File.Exists(Path.Combine(gameRoot, Marker)))
            throw new IOException("Esta é a cópia separada da tradução. Selecione a instalação original da Steam.");
        RequireGameClosed();
        gameRoot = Full(gameRoot);
        string backups = Path.Combine(gameRoot, ".nima-ptbr-backup-" + Build);
        Directory.CreateDirectory(backups);
        using (var operationLock = new FileStream(Path.Combine(backups, "instalador.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
        using (var payload = Assembly.GetExecutingAssembly().GetManifestResourceStream("patch.gz"))
        using (var zip = new GZipStream(payload, CompressionMode.Decompress))
        using (var recipe = new BinaryReader(zip)) {
            var files = new List<FileChange>();
            var committed = new List<FileChange>();
            byte[] buffer = new byte[1024 * 1024];
            try {
                int total = recipe.ReadInt32();
                for (int i = 0; i < total; i++) {
                    string rel = recipe.ReadStringPath();
                    var change = new FileChange { Original = Bytes(recipe, 32), Translated = Bytes(recipe, 32) };
                    int operations = recipe.ReadInt32();
                    if (operations == 0) continue;
                    change.RelativePath = rel;
                    change.GamePath = Path.Combine(gameRoot, rel);
                    change.BackupPath = Path.Combine(backups, rel);
                    change.StagedPath = change.BackupPath + ".pendente";
                    files.Add(change);
                    progress("Conferindo " + Path.GetFileName(rel));
                    bool original = HasOriginal(change.GamePath, change);
                    if (!original && !Matches(change.GamePath, change.Translated))
                        throw new IOException("O arquivo abaixo difere da build Steam compatível " + Build + ":\n" + rel
                            + "\n\nConfira se a Steam atualizou o jogo ou se há outra modificação instalada.");
                    if ((File.Exists(change.BackupPath) || !original) && !HasOriginal(change.BackupPath, change))
                        throw new IOException("A cópia de segurança está ausente ou inválida:\n" + rel
                            + "\n\nUse a verificação de integridade da Steam para recuperar os arquivos originais.");
                    change.NeedsChange = restore ? !original : original;
                    if (change.NeedsChange) {
                        Directory.CreateDirectory(Path.GetDirectoryName(change.StagedPath));
                        if (restore) {
                            File.Copy(change.BackupPath, change.StagedPath, true);
                        } else {
                            using (var output = File.Create(change.StagedPath)) Render(recipe, change, operations, buffer, output);
                            operations = 0;
                        }
                        if (!Matches(change.StagedPath, restore ? change.Original : change.Translated))
                            throw new InvalidDataException("Falha na conferência do arquivo preparado:\n" + rel);
                    }
                    Skip(recipe, operations);
                }
                RequireGameClosed();
                foreach (var change in files) {
                    if (!change.NeedsChange) continue;
                    if (!Matches(change.GamePath, restore ? change.Translated : change.Original))
                        throw new IOException("A Steam ou outro programa alterou o arquivo durante a instalação:\n" + change.RelativePath);
                    progress((restore ? "Restaurando " : "Aplicando PT-BR em ") + Path.GetFileName(change.RelativePath));
                    string save = restore ? change.StagedPath + ".anterior" : change.BackupPath;
                    if (!restore && File.Exists(save)) save = null;
                    File.Replace(change.StagedPath, change.GamePath, save);
                    committed.Add(change);
                }
            } catch (Exception originalError) {
                // Keep the original backup so the operation can be retried after a failed rollback.
                for (int i = committed.Count - 1; i >= 0; i--) {
                    var change = committed[i];
                    try {
                        string previous = restore ? change.StagedPath + ".anterior" : change.BackupPath;
                        File.Copy(previous, change.StagedPath, true);
                        File.Replace(change.StagedPath, change.GamePath, null);
                    } catch (Exception rollbackError) {
                        throw new IOException(originalError.Message + "\n\nA restauração automática foi interrompida. Abra o instalador novamente.",
                            new AggregateException(originalError, rollbackError));
                    }
                }
                throw;
            } finally {
                foreach (var change in files) {
                    if (File.Exists(change.StagedPath)) File.Delete(change.StagedPath);
                    if (File.Exists(change.StagedPath + ".anterior")) File.Delete(change.StagedPath + ".anterior");
                }
            }
            if (restore) {
                foreach (var change in files) if (File.Exists(change.BackupPath)) File.Delete(change.BackupPath);
            }
            return committed.Count;
        }
    }

    static string ReadStringPath(this BinaryReader reader) {
        return System.Text.Encoding.UTF8.GetString(Bytes(reader, reader.ReadInt32())).Replace('/', '\\');
    }
}
