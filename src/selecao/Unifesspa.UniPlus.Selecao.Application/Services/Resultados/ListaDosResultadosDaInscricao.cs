namespace Unifesspa.UniPlus.Selecao.Application.Services.Resultados;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Resultados;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Os resultados publicados da classificação, cada um com o que diz da inscrição.</summary>
public sealed class ListaDosResultadosDaInscricao(
    LeituraDasPublicacoesDaClassificacao publicacoes,
    HabilitacaoDaInscricao habilitacoes,
    IAtoDoProcessoRepository atos,
    IResultadoDaPessoaNaClassificacao resultados,
    MontagemDosDetalhesDoResultado detalhes,
    IPrazoDeRecursoRepository prazos)
{
    public async Task<Result<IReadOnlyList<ResultadoDaInscricaoDto>>> ListarAsync(Inscricao inscricao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(inscricao);
        // O rascunho não é inscrição enviada: não entrou em resultado algum.
        if (inscricao.EhRascunho)
        {
            return Result<IReadOnlyList<ResultadoDaInscricaoDto>>.Success([]);
        }

        return await ListarDaInscricaoEnviadaAsync(inscricao, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<IReadOnlyList<ResultadoDaInscricaoDto>>> ListarDaInscricaoEnviadaAsync(
        Inscricao inscricao, CancellationToken cancellationToken)
    {
        IReadOnlyList<AtoDoProcesso> atosDoProcesso = await atos.ListarDoProcessoAsync(inscricao.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        Result<IReadOnlyList<PublicacaoDaClassificacao>> publicadas = await publicacoes
            .ListarAsync(inscricao.ProcessoSeletivoId, atosDoProcesso, cancellationToken).ConfigureAwait(false);

        return publicadas.IsFailure
            ? Result<IReadOnlyList<ResultadoDaInscricaoDto>>.Failure(publicadas.Error!)
            : Result<IReadOnlyList<ResultadoDaInscricaoDto>>.Success(
                await DaInscricaoAsync(inscricao, publicadas.Value!, atosDoProcesso, cancellationToken).ConfigureAwait(false));
    }

    private async Task<List<ResultadoDaInscricaoDto>> DaInscricaoAsync(
        Inscricao inscricao, IReadOnlyList<PublicacaoDaClassificacao> publicadas, IReadOnlyList<AtoDoProcesso> atosDoProcesso, CancellationToken cancellationToken)
    {
        Dictionary<Guid, PrazoDeRecurso> prazosPorAto = (await prazos.ListarDoProcessoAsync(inscricao.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false))
            .ToDictionary(static prazo => prazo.AtoId);
        VersoesCitadasNoResultado versoes = detalhes.AbrirVersoes(inscricao.ProcessoSeletivoId, publicadas);
        List<(AtoDoProcesso Ato, ResultadoDaInscricaoDto Resultado)> lista = await DaClassificacaoAsync(
            inscricao, publicadas, versoes, prazosPorAto, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<HabilitacaoPublicada> lidas = await habilitacoes.ListarAsync(inscricao.ProcessoSeletivoId, inscricao.Id, atosDoProcesso, versoes, cancellationToken).ConfigureAwait(false);
        lista.AddRange(lidas.Select(h => (h.Ato, MontarHabilitacao(h, prazosPorAto.GetValueOrDefault(h.Ato.Id)))));
        return [.. lista.OrderByDescending(static item => item.Ato.PublicadoEm)
            .ThenByDescending(static item => item.Ato.OrdemDeRegistro).Select(static item => item.Resultado)];
    }

    private async Task<List<(AtoDoProcesso Ato, ResultadoDaInscricaoDto Resultado)>> DaClassificacaoAsync(
        Inscricao inscricao, IReadOnlyList<PublicacaoDaClassificacao> publicadas, VersoesCitadasNoResultado versoes,
        Dictionary<Guid, PrazoDeRecurso> prazosPorAto, CancellationToken cancellationToken)
    {
        List<(AtoDoProcesso Ato, ResultadoDaInscricaoDto Resultado)> lista = [];
        foreach (PublicacaoDaClassificacao publicacao in publicadas)
        {
            ResultadoDaPessoaNaClassificacao? daPessoa = await resultados
                .ObterAsync(inscricao.ProcessoSeletivoId, publicacao.UltimoAtoId, inscricao.Id, cancellationToken).ConfigureAwait(false);
            DetalhesDoResultado lidos = await detalhes.MontarAsync(publicacao, daPessoa, versoes, cancellationToken).ConfigureAwait(false);
            bool? participou = daPessoa is null ? null : daPessoa.Cursos.Count > 0;
            lista.Add((publicacao.Original, Montar(publicacao, participou, lidos, prazosPorAto.GetValueOrDefault(publicacao.Original.Id))));
        }

        return lista;
    }

    private static ResultadoDaInscricaoDto Montar(
        PublicacaoDaClassificacao publicacao, bool? participou, DetalhesDoResultado detalhes, PrazoDeRecurso? prazo) =>
        new(
            Publicacao(publicacao),
            participou,
            detalhes.Cursos,
            detalhes.Parecer,
            detalhes.Responsavel,
            prazo is null ? null : new(prazo.Id, PrazoDeRecursoAbertoDto.De(prazo)),
            Habilitacao: null);

    private static ResultadoDaInscricaoDto MontarHabilitacao(HabilitacaoPublicada habilitacao, PrazoDeRecurso? prazo) =>
        new(Publicacao(habilitacao), null, [], null, ResponsavelPeloResultado.DaFase(habilitacao.Fase, habilitacao.VersaoConfiguracaoId),
            prazo is null ? null : new(prazo.Id, PrazoDeRecursoAbertoDto.De(prazo)),
            new(habilitacao.ChamadaNumero, [.. habilitacao.Analises.Select(Analise)]));

    private static AnaliseNoResultadoDto Analise(AnaliseDaHabilitacao analise) => new(
        CodigoComRotulo<TipoDeBanca>.De(analise.Assunto),
        CodigoComRotulo<SituacaoDaAnaliseDaPessoa>.De(analise.Deferida ? SituacaoDaAnaliseDaPessoa.Deferida : SituacaoDaAnaliseDaPessoa.Indeferida),
        analise.BancaId is null ? null : new(analise.Assunto.Codigo(), analise.NomeDaBanca!),
        analise.Motivos);

    private static PublicacaoDoResultadoDto Publicacao(HabilitacaoPublicada habilitacao) => new(
        habilitacao.UltimoAtoId, habilitacao.Ato.TipoCodigo, habilitacao.Ato.TipoNome, habilitacao.Ato.CicloDaPublicacao!.Value,
        habilitacao.Ato.PublicadoEm, ProjecaoDoPapelDaPublicacao.De(habilitacao.Ato.PublicacaoComContexto!.Item.Papel)!);

    private static PublicacaoDoResultadoDto Publicacao(PublicacaoDaClassificacao publicacao) => new(
        publicacao.UltimoAtoId,
        publicacao.Original.TipoCodigo,
        publicacao.Original.TipoNome,
        publicacao.Original.CicloDaPublicacao!.Value,
        publicacao.Original.PublicadoEm,
        ProjecaoDoPapelDaPublicacao.De(publicacao.Item.Papel)!);
}
