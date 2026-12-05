namespace Unifesspa.UniPlus.ArquivosEnviados;

public interface IArquivoConfirmadoPeloServidorRepository : IArquivoEnviadoRepository
{
    /// <summary>
    /// Reivindica atomicamente a confirmação — <c>UPDATE ... WHERE id = @id AND status =
    /// Pendente</c>, sem passar pelo change tracker. Duas confirmações concorrentes
    /// (Idempotency-Keys diferentes) nunca ganham as duas: a perdedora bloqueia no bloqueio de linha
    /// do Postgres e, quando o bloqueio termina, sua condição não bate mais, então afeta zero linhas. Só depois
    /// de reivindicar com sucesso a confirmação grava a cópia — a perdedora nunca escreve
    /// no armazenamento. A cópia é gravada antes do commit do registro: se a gravação desse registro é
    /// desfeita, a cópia fica sem registro confirmado e sai com o pendente vencido, pela chave que a
    /// entidade calcula (<c>ChaveDaCopiaGravada</c>).
    /// </summary>
    Task<bool> TentarReivindicarConfirmacaoAsync(Guid id, CancellationToken cancellationToken = default);
}
