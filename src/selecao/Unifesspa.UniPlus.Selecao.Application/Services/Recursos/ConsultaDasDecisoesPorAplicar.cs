namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Consulta as decisões sobre nota que ainda precisam ser processadas.</summary>
public sealed class ConsultaDasDecisoesPorAplicar(ConfiguracaoVigenteDoProcesso configuracoes, ILeitorDasCorrecoesDoRecurso correcoes,
    AplicacaoDaDecisaoSobreNota aplicacao, ILeituraNoMesmoInstante leitura, TimeProvider relogio)
{
    internal Task<Result<PaginaDeDecisoesDeRecursoPorAplicar>> ListarAsync(ListarDecisoesDeRecursoPorAplicarQuery query, CancellationToken ct) =>
        leitura.LerAsync(cancelamento => ListarNoInstanteAsync(query, cancelamento), ct);

    private async Task<Result<PaginaDeDecisoesDeRecursoPorAplicar>> ListarNoInstanteAsync(ListarDecisoesDeRecursoPorAplicarQuery query, CancellationToken ct)
    {
        Result<ConfiguracaoVigente> lida = await configuracoes.LerDaVersaoAsync(query.ProcessoSeletivoId, query.Item.VersaoConfiguracaoId, ct).ConfigureAwait(false);
        if (lida.IsFailure) return Result<PaginaDeDecisoesDeRecursoPorAplicar>.Failure(lida.Error!);
        DomainError? recusa = ConferenciaDoItemDaDecisaoSobreNota.Conferir(lida.Value!.Configuracao, query.Item.ProdutoId);
        if (recusa is not null) return Result<PaginaDeDecisoesDeRecursoPorAplicar>.Failure(recusa);
        PaginaDasDecisoesPorAplicar pagina = await correcoes.ListarPorAplicarAsync(query.ProcessoSeletivoId, query.Pagina, ct).ConfigureAwait(false);
        DateTimeOffset agora = relogio.GetUtcNow();
        List<DecisaoDeRecursoPorAplicarDto> itens = [];
        foreach (DecisaoPorAplicar decisao in pagina.Itens)
            itens.Add(await DescreverAsync(query.ProcessoSeletivoId, decisao, agora, ct).ConfigureAwait(false));
        return Result<PaginaDeDecisoesDeRecursoPorAplicar>.Success(new(itens, pagina.Anterior, pagina.Proximo));
    }

    private async Task<DecisaoDeRecursoPorAplicarDto> DescreverAsync(Guid processoId, DecisaoPorAplicar decisao, DateTimeOffset agora, CancellationToken ct)
    {
        CausaDaDecisaoPorAplicar? causa;
        try
        {
            DomainError? impedimento = await aplicacao.ConferirAsync(processoId, decisao.JulgamentoId, decisao.DecisaoId, ct).ConfigureAwait(false);
            causa = impedimento is not null ? CausaDoImpedimentoDaNota.De(impedimento)
                : agora - decisao.DecididaEm >= PrazosDaAplicacaoDaNota.EsperaPelaAplicacaoAutomatica ? CausaDaDecisaoPorAplicar.AplicacaoNaoConfirmada : null;
        }
        catch (FalhaTecnicaNaAplicacaoDaNotaException) { causa = CausaDaDecisaoPorAplicar.FalhaTecnica; }
        SituacaoDaDecisaoPorAplicar situacao = causa is null ? SituacaoDaDecisaoPorAplicar.AguardaAplicacaoAutomatica : SituacaoDaDecisaoPorAplicar.PrecisaDeAcao;
        return new(decisao.DecisaoId, decisao.JulgamentoId, decisao.DecididaEm, CodigoComRotulo<SituacaoDaDecisaoPorAplicar>.De(situacao),
            causa is { } valor ? CodigoComRotulo<CausaDaDecisaoPorAplicar>.De(valor) : null);
    }
}
