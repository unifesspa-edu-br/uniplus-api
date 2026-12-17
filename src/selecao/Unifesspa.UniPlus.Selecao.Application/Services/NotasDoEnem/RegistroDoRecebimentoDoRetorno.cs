namespace Unifesspa.UniPlus.Selecao.Application.Services.NotasDoEnem;

using Domain.Entities;
using Domain.Enums;
using Domain.Interfaces;

using DTOs.NotasDoEnem;

using Kernel.Results;

using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;

public sealed partial class RegistroDoRecebimentoDoRetorno(IRecebimentoDeParteDoEnvioRepository recebimentos,
    IUserContext usuario, ILogger<RecebimentoDoRetornoDoInep> logger, TimeProvider relogio)
{
    public DateTimeOffset Agora => relogio.GetUtcNow();

    internal async Task<RecebimentoDeParteDoEnvio> RegistrarAsync(
        ImportacaoDeNotasPreparada preparada, LoteDeNotasDoEnem lote, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        RecebimentoDeParteDoEnvio recebimento = RecebimentoDeParteDoEnvio.Registrar(preparada.Parte.EnvioId,
            preparada.Parte.NumeroDaParte, lote.Id, new(usuario.UserId ?? string.Empty, usuario.NomeCompleto, agora));
        await recebimentos.AdicionarAsync(recebimento, cancellationToken).ConfigureAwait(false);
        return recebimento;
    }

    public Result<ImportacaoDeNotasDto> Responder(DesfechoDoRecebimento desfecho)
    {
        ArgumentNullException.ThrowIfNull(desfecho);
        bool criado = desfecho.Efeito is EfeitoDoRecebimentoDoRetorno.RegistrarSoORecebimento or EfeitoDoRecebimentoDoRetorno.RegistrarLoteERecebimento;
        RecebimentoDeParteDoEnvio recebimento = desfecho.Recebimento!;
        LogImportacao(desfecho.Lote.Id, desfecho.Lote.ProcessoSeletivoId,
            desfecho.Efeito == EfeitoDoRecebimentoDoRetorno.RegistrarLoteERecebimento ? desfecho.Lote.TotalDeInscritosAtualizados : 0);
        return Result<ImportacaoDeNotasDto>.Success(new(desfecho.Lote.Id, desfecho.Lote.TotalDeInscritosAtualizados, criado,
            new(recebimento.Id, recebimento.GeracaoDeEnvioId, recebimento.NumeroDaParte, criado, desfecho.DoUltimoEnvio)));
    }
    [LoggerMessage(Level = LogLevel.Information, Message = "Importação {LoteId} de notas do ENEM no processo {ProcessoId}: {PessoasAtualizadas} pessoas atualizadas")]
    private partial void LogImportacao(Guid loteId, Guid processoId, int pessoasAtualizadas);
}
