namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class LeituraDoContextoDasNotas(
    ConfiguracaoVigenteDoProcesso configuracoes, IInscritosDaEdicaoDoEnem inscritos,
    ILeitorDaEvidenciaDoRetornoDoInep evidencias, AvaliacoesVigentesDaEtapa avaliacoes)
{
    internal async Task<Result<ContextoDasNotasDaProposta>> LerAsync(
        Guid processoId, Guid inscricaoId, DateTimeOffset instante, CancellationToken ct)
    {
        Result<ConfiguracaoVigente> lida = await configuracoes.LerAsync(processoId, instante, ct).ConfigureAwait(false);
        if (lida.IsFailure) return Result<ContextoDasNotasDaProposta>.Failure(lida.Error!);
        ConfiguracaoVigente vigente = lida.Value!;
        Result<JanelaDaInscricao> periodo = JanelaDaInscricao.Da(vigente.Configuracao, vigente.Dados);
        if (periodo.IsFailure) return Result<ContextoDasNotasDaProposta>.Failure(periodo.Error!);
        EtapaProcesso? etapaDoEnem = vigente.Configuracao.Avaliacao.Etapas.SingleOrDefault(e => e.ComponeNota && e.DeclaraNotaDoEnem);
        if (etapaDoEnem is null) return ComImpedimento([], JulgamentoDeRecursoErrorCodes.PropostaNaoAceitaNota, "Este processo não usa a nota do ENEM.");
        IReadOnlyList<string> codigos = await inscritos.ListarEdicoesDaInscricaoAsync(processoId, inscricaoId, ct).ConfigureAwait(false);
        PedidoDaEvidenciaDoRetornoDoInep pedido = new(processoId, etapaDoEnem.Id, periodo.Value!, instante, codigos, [inscricaoId]);
        return await MontarAsync(pedido, inscricaoId, vigente.Configuracao, ct).ConfigureAwait(false);
    }

    private async Task<Result<ContextoDasNotasDaProposta>> MontarAsync(PedidoDaEvidenciaDoRetornoDoInep pedido,
        Guid inscricaoId, ConfiguracaoPublicada configuracao, CancellationToken ct)
    {
        IReadOnlyList<EvidenciasDaInscricaoDoInep> lidas = await evidencias.LerAsync(pedido, ct).ConfigureAwait(false);
        Dictionary<int, EdicaoDoEnemDaNota> edicaoPorAno = pedido.EdicoesCodigo.Select(EdicaoDoEnemDaNota.De).ToDictionary(e => e.Ano);
        EdicaoDoEnemDaNota[] edicoes = [.. lidas.SelectMany(e => e.Evidencias).Where(e => e.Forma != FormaDaEvidenciaDoInep.EdicaoNaoIndicada)
            .Select(e => edicaoPorAno[e.EdicaoDoExame])];
        AvaliacoesVigentesLidas notas = await avaliacoes.ListarAsync(configuracao, pedido.ProcessoSeletivoId, pedido.EtapaProcessoId, [inscricaoId], ct).ConfigureAwait(false);
        notas = ConsiderarRetorno(notas, lidas);
        if (notas.Avaliacoes.Any(a => a.Situacao == SituacaoDaAvaliacao.EmConflito))
            return ComImpedimento(edicoes, JulgamentoDeRecursoErrorCodes.ConflitoDoInep, "Há duas linhas do INEP sem decisão para esta inscrição. Quem decide é o avaliador designado da banca de importação das notas do INEP, nos conflitos da importação; depois disso a nota pode ser proposta.");
        EditalParaApuracaoDaNota edital = EditalParaApuracaoDaNota.De(configuracao);
        List<AvaliacaoParaProposta> resultado = [.. notas.Avaliacoes.Select(a => Preliminar(a, edital))];
        resultado.AddRange(notas.CursosSemLinhaConcorrente.Select(c => SemAvaliacao(c.Edicao, c.OfertaCursoOrigemId, edital, true)));
        await CompletarAsync(pedido.ProcessoSeletivoId, inscricaoId, edicoes, notas, edital, resultado, ct).ConfigureAwait(false);
        return Result<ContextoDasNotasDaProposta>.Success(new(edicoes, resultado) { EtapaProcessoId = pedido.EtapaProcessoId });
    }

    private static Result<ContextoDasNotasDaProposta> ComImpedimento(IReadOnlyList<EdicaoDoEnemDaNota> edicoes, string codigo, string mensagem) =>
        Result<ContextoDasNotasDaProposta>.Success(new(edicoes, []) { Impedimento = new DomainError(codigo, mensagem) });

    private static AvaliacoesVigentesLidas ConsiderarRetorno(AvaliacoesVigentesLidas notas, IReadOnlyList<EvidenciasDaInscricaoDoInep> evidencias)
    {
        HashSet<int> semResultado = [.. evidencias.SelectMany(e => e.Evidencias)
            .Where(e => e.Forma == FormaDaEvidenciaDoInep.SemResultado).Select(e => e.EdicaoDoExame)];
        HashSet<(Guid, EdicaoDoEnemDaNota)> eliminados = [.. notas.CursosSemLinhaConcorrente.Select(static c => (c.OfertaCursoOrigemId, c.Edicao))];
        return notas with
        {
            Avaliacoes = [.. notas.Avaliacoes.Where(a => a.VeioDeRecurso || (!semResultado.Contains(a.Edicao.Ano) && !eliminados.Contains((a.OfertaCursoId, a.Edicao))))],
            CursosSemLinhaConcorrente = [.. notas.CursosSemLinhaConcorrente.Where(c => !semResultado.Contains(c.Edicao.Ano))],
        };
    }

    private async Task CompletarAsync(Guid processoId, Guid inscricaoId, IReadOnlyList<EdicaoDoEnemDaNota> edicoes,
        AvaliacoesVigentesLidas notas, EditalParaApuracaoDaNota edital, List<AvaliacaoParaProposta> resultado, CancellationToken ct)
    {
        IReadOnlyList<Guid> cursos = await inscritos.ListarCursosDaInscricaoAsync(processoId, inscricaoId, ct).ConfigureAwait(false);
        foreach (EdicaoDoEnemDaNota edicao in edicoes)
        {
            foreach (Guid curso in cursos)
                if (!notas.Avaliacoes.Any(a => a.Edicao == edicao && a.OfertaCursoId == curso)
                    && !notas.CursosSemLinhaConcorrente.Any(c => c.Edicao == edicao && c.OfertaCursoOrigemId == curso))
                    resultado.Add(SemAvaliacao(edicao, curso, edital, false));
        }
    }

    private static AvaliacaoParaProposta Preliminar(AvaliacaoVigente avaliacao, EditalParaApuracaoDaNota edital) =>
        new(avaliacao.Edicao, avaliacao.OfertaCursoId, avaliacao.GrupoAreaEnemCodigo, avaliacao, avaliacao,
            edital.Quadro[edital.GrupoPorOferta[avaliacao.OfertaCursoId]], false);

    private static AvaliacaoParaProposta SemAvaliacao(EdicaoDoEnemDaNota edicao, Guid curso, EditalParaApuracaoDaNota edital, bool eliminadas) =>
        new(edicao, curso, edital.GrupoPorOferta[curso], null, null, edital.Quadro[edital.GrupoPorOferta[curso]], eliminadas);
}
