namespace Unifesspa.UniPlus.Selecao.Application.Services.NotasDoEnem;

using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Os totais da importação das notas de uma etapa, por edição do ENEM, sem identificar nenhuma inscrição.</summary>
/// <remarks>
/// A consulta completa vem das mesmas pendências que impedem a confirmação, e é nula quando as inscrições não puderam ser conferidas. Os
/// conflitos vêm sempre da lista deles: enquanto falta uma parte do retorno, a pendência da inscrição é a da consulta, e não a do conflito.
/// Não autoriza e não trava.
/// </remarks>
public sealed class LeituraDoResumoDaImportacaoDasNotas(ILeitorDasEdicoesDoEnem edicoes, ILeitorDosConflitosDoRetornoDoInep conflitos,
    ILeitorDasInscricoesParticipantes participantes)
{
    internal async Task<ResumoDaImportacaoDasNotasDto> LerAsync(Guid processoSeletivoId, Guid etapaProcessoId,
        ConfiguracaoPublicada configuracao, CalculoConferido conferido, CancellationToken cancellationToken)
    {
        IReadOnlyList<ResumoDaEdicaoDoEnem> resumos = await edicoes.ResumirAsync(
            processoSeletivoId, etapaProcessoId, EdicoesDeclaradas(configuracao), cancellationToken).ConfigureAwait(false);
        List<EdicaoLida> lidas = [];
        foreach (ResumoDaEdicaoDoEnem resumo in resumos)
        {
            IReadOnlyList<ConflitoDoRetornoDoInep> encontrados = await conflitos.ListarAsync(
                processoSeletivoId, etapaProcessoId, resumo.EdicaoCodigo, cancellationToken).ConfigureAwait(false);
            lidas.Add(Ler(resumo, VigentesCompletos(encontrados, configuracao, etapaProcessoId, resumo.EdicaoCodigo), conferido.Inscricoes));
        }

        int inscricoes = conferido.Contagem?.Total
            ?? await participantes.ContarAsync(processoSeletivoId, cancellationToken).ConfigureAwait(false);
        return Montar(lidas, inscricoes, conferido.Contagem);
    }

    private static string[] EdicoesDeclaradas(ConfiguracaoPublicada configuracao) =>
        [.. configuracao.Coleta.OpcoesDeclaradas
            .Where(static opcao => string.Equals(opcao.DadoCodigo, EdicaoDoEnem.Dado, StringComparison.Ordinal))
            .Select(static opcao => opcao.Codigo)];

    private static (ConflitoDoRetornoDoInep Conflito, bool Pendente)[] VigentesCompletos(
        IReadOnlyList<ConflitoDoRetornoDoInep> encontrados, ConfiguracaoPublicada configuracao, Guid etapaProcessoId, string edicao)
    {
        LinhasQueConcorremNoCurso apuracao = LinhasQueConcorremNoCurso.De(configuracao, etapaProcessoId, EdicaoDoEnemDaNota.De(edicao).Ano);
        return [.. encontrados.Where(static conflito => conflito.Vigente).Select(apuracao.Completar)
            .Select(conflito => (conflito, apuracao.ConflitoPendente(conflito)))];
    }

    private static EdicaoLida Ler(ResumoDaEdicaoDoEnem resumo, (ConflitoDoRetornoDoInep Conflito, bool Pendente)[] vigentes,
        InscricoesConferidasParaOCalculo? conferidas)
    {
        HashSet<Guid> semDecisao = [.. vigentes.Where(static item => item.Pendente).Select(static item => item.Conflito.Inscricao.Id)];
        // Quem ainda tem um curso sem decisão conta só como sem decisão.
        int decididos = vigentes.Where(static item => !item.Pendente && item.Conflito.Decisoes.Count > 0)
            .Select(static item => item.Conflito.Inscricao.Id).Distinct().Count(inscricao => !semDecisao.Contains(inscricao));
        bool? completa = conferidas is null ? null : !FaltaResposta(conferidas, resumo.EdicaoCodigo);
        return new(new(resumo.EdicaoCodigo, resumo.UltimoEnvio?.TotalDePartes ?? 0, resumo.PartesRecebidas, completa, semDecisao.Count), decididos);
    }

    private static bool FaltaResposta(InscricoesConferidasParaOCalculo conferidas, string edicao) =>
        conferidas.Pendencias.Any(pendencia => pendencia.Causa == CausaDaPendenciaDoCalculo.ConsultaAoInepIncompleta
            && string.Equals(pendencia.Edicao?.Codigo, edicao, StringComparison.Ordinal));

    // Sem a consulta completa em toda edição, ainda há quem aguarde resposta: não se diz quantos ficaram sem resultado.
    private static ResumoDaImportacaoDasNotasDto Montar(List<EdicaoLida> lidas, int inscricoes, InscricoesNaImportacao? contagem) => new(
        inscricoes, [.. lidas.Select(static lida => lida.Edicao)],
        lidas.TrueForAll(static lida => lida.Edicao.ConsultaCompleta == true) ? contagem?.SemResultadoEmNenhumaEdicao : null,
        lidas.Sum(static lida => lida.ConflitosDecididos), lidas.Sum(static lida => lida.Edicao.ConflitosSemDecisao));

    private sealed record EdicaoLida(EdicaoNaImportacaoDasNotasDto Edicao, int ConflitosDecididos);
}
