namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

/// <summary>Lê o que decide os registros de presença e de falta de uma sessão, com os bloqueios já tomados.</summary>
public sealed class LeituraParaRegistrarPresencas(LeituraDaSituacaoDaBanca situacoes, MotivosDaFaltaNaChamada motivos,
    IAgendaDasBancasRepository agenda, LeituraDasRegrasDaChamada chamadas, ToleranciaDaPessoaNaSessao tolerancias)
{
    /// <summary>Falha sozinha quando não se consegue ler se o resultado já foi publicado.</summary>
    internal async Task<Result<PresencasLidas>> LerAsync(
        SessaoAgendada sessao, PresencasPreparadas pedido, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<SituacaoDaBancaNaChamada> situacao = await situacoes
            .LerAsync(pedido.Alvo.Acesso.Ato, sessao.ProcessoSeletivoId, sessao.ChamadaId, instante, cancellationToken).ConfigureAwait(false);
        return situacao.IsSuccess
            ? Result<PresencasLidas>.Success(
                await DaSessaoAsync(sessao, pedido.Pedidas, situacao.Value!.ResultadoPublicado, cancellationToken).ConfigureAwait(false))
            : Result<PresencasLidas>.Failure(situacao.Error!);
    }

    private async Task<PresencasLidas> DaSessaoAsync(
        SessaoAgendada sessao, PresencasPedidas pedidas, bool resultadoPublicado, CancellationToken cancellationToken)
    {
        Guid[] participacoes = [.. pedidas.Registros.Select(static registro => registro.ParticipacaoId).OfType<Guid>().Distinct()];
        IReadOnlyCollection<PresencaDaParticipacao> lidas = await agenda
            .ListarPresencasAsync(sessao.Id, participacoes, cancellationToken).ConfigureAwait(false);
        IReadOnlyCollection<Guid> daFalta = await MotivosAsync(sessao, cancellationToken).ConfigureAwait(false);
        PrimeiroDiaPermitido primeiroDia = await chamadas.PrimeiroDiaAsync(sessao, cancellationToken).ConfigureAwait(false);
        int? tolerancia = await ToleranciaAsync(sessao, cancellationToken).ConfigureAwait(false);
        return new(lidas, daFalta, resultadoPublicado, primeiroDia, tolerancia);
    }

    private async Task<IReadOnlyCollection<Guid>> MotivosAsync(SessaoAgendada sessao, CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<Guid, IReadOnlyList<MotivoParaDecidirDto>> daVersao = await motivos
            .LerAsync(sessao.ProcessoSeletivoId, sessao.BancaId, [sessao.VersaoConfiguracaoId], cancellationToken).ConfigureAwait(false);
        return [.. daVersao[sessao.VersaoConfiguracaoId].Select(static motivo => motivo.MotivoDeDecisaoId)];
    }

    private async Task<int?> ToleranciaAsync(SessaoAgendada sessao, CancellationToken cancellationToken)
    {
        SessaoMarcada marcada = new(sessao.BancaId, sessao.AgendadaEm);
        return (await tolerancias.LerAsync(sessao.ProcessoSeletivoId, [marcada], cancellationToken).ConfigureAwait(false))[marcada];
    }
}
