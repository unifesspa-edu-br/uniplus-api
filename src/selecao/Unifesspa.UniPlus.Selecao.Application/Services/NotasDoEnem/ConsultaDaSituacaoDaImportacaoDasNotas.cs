namespace Unifesspa.UniPlus.Selecao.Application.Services.NotasDoEnem;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Diz à banca se a importação das notas pode ser confirmada, o que falta e em que situação está o cálculo.</summary>
/// <remarks>Não trava o processo: lê tudo no mesmo instante, e a resposta vale para ele.</remarks>
public sealed class ConsultaDaSituacaoDaImportacaoDasNotas(ConfiguracaoVigenteDoProcesso configuracoes,
    LeituraDaSituacaoDaImportacaoDasNotas importacao, IVerificadorDeAcesso verificador, ILeituraNoMesmoInstante leitura, TimeProvider relogio)
{
    internal async Task<Result<SituacaoDaImportacaoDasNotasDto>> ObterAsync(
        ObterSituacaoDaImportacaoDasNotasQuery query, CancellationToken cancellationToken)
    {
        Result<Lido> lido = await leitura.LerAsync(cancelamento => LerAsync(query, cancelamento), cancellationToken).ConfigureAwait(false);
        if (lido.IsFailure) return Result<SituacaoDaImportacaoDasNotasDto>.Failure(lido.Error!);
        ResultadoDoAcesso confirmar = await CapacidadesNosAtosDoInep.PodeNoContextoAsync(verificador, query.ProcessoSeletivoId,
            query.AtoAutorizado, PermissaoSelecao.NotasEnemImportar, cancellationToken).ConfigureAwait(false);
        Guid? produtoId = await ItemQueAPessoaConsultaAsync(query.ProcessoSeletivoId, lido.Value!.Vigente, cancellationToken).ConfigureAwait(false);
        return Result<SituacaoDaImportacaoDasNotasDto>.Success(Montar(lido.Value!, confirmar == ResultadoDoAcesso.Permitido, produtoId));
    }

    private async Task<Result<Lido>> LerAsync(ObterSituacaoDaImportacaoDasNotasQuery query, CancellationToken cancellationToken)
    {
        DateTimeOffset instante = relogio.GetUtcNow();
        Result<ConfiguracaoVigente> vigente = await configuracoes.LerAsync(query.ProcessoSeletivoId, instante, cancellationToken).ConfigureAwait(false);
        if (vigente.IsFailure) return Result<Lido>.Failure(vigente.Error!);
        if (query.AtoAutorizado.RecusaPorConfiguracaoAlterada(vigente.Value!.VersaoConfiguracaoId) is { } mudou)
            return Result<Lido>.Failure(mudou);
        Result<ImportacaoLida> lida = await importacao.LerAsync(
            query.ProcessoSeletivoId, query.EtapaProcessoId, vigente.Value, instante, cancellationToken).ConfigureAwait(false);
        return lida.IsSuccess ? Result<Lido>.Success(new(vigente.Value, instante, lida.Value!)) : Result<Lido>.Failure(lida.Error!);
    }

    // O item só serve de ligação para a classificação: não vai a quem não pode consultá-la.
    private async Task<Guid?> ItemQueAPessoaConsultaAsync(Guid processoSeletivoId, ConfiguracaoVigente vigente, CancellationToken cancellationToken)
    {
        if (PublicacaoDoResultadoDaClassificacao.ItemDoPrimeiroResultado(vigente.Configuracao) is not { } produtoId
            || ResolvedorDoItemDaClassificacao.Em(vigente, produtoId) is not { } item)
        {
            return null;
        }

        ResultadoDoAcesso acesso = await verificador.PodeAsync(PermissaoSelecao.ClassificacaoConsultar.Requisito,
            AcessoAoProcesso.ResourceDaClassificacao(item.Fase, processoSeletivoId), cancellationToken).ConfigureAwait(false);
        return acesso == ResultadoDoAcesso.Permitido ? produtoId : null;
    }

    private static SituacaoDaImportacaoDasNotasDto Montar(Lido lido, bool podeConfirmar, Guid? produtoId)
    {
        CalculoConferido conferido = lido.Importacao.Conferido;
        VagasDeclaradas vagas = lido.Vigente.Configuracao.Vagas;
        IReadOnlyList<DomainError>? avisos = conferido.AvisosDaConfirmacao(vagas);
        return new(podeConfirmar, Confirmacao(lido.Importacao.Confirmacao), Causas(conferido.ImpedimentosDaConfirmacao(vagas)),
            avisos is null ? null : Causas(avisos), lido.Importacao.Resumo,
            new(CodigoComRotulo<SituacaoDaClassificacaoDoItem>.De(lido.Importacao.Calculo.Situacao), lido.Importacao.Calculo.CalculoId, produtoId),
            lido.Instante);
    }

    private static UltimaConfirmacaoDaImportacaoDasNotasDto? Confirmacao(UltimaConfirmacaoLida? lida) => lida is null
        ? null
        : new(lida.Confirmacao.Id, lida.Confirmacao.ConfirmadaEm, lida.MotivoDeNaoValer is null,
            lida.MotivoDeNaoValer is { } motivo ? CodigoComRotulo<MotivoDaConfirmacaoSemValor>.De(motivo) : null);

    private static CausaDoImpedimentoDoCalculoDto[] Causas(IReadOnlyList<DomainError> causas) =>
        [.. causas.Select(static causa => new CausaDoImpedimentoDoCalculoDto(causa.Code, causa.Message))];

    private sealed record Lido(ConfiguracaoVigente Vigente, DateTimeOffset Instante, ImportacaoLida Importacao);
}
