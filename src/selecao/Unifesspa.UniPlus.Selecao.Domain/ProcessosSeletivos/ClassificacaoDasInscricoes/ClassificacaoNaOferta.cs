namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OrdemDosCandidatos;

/// <summary>Ordena as pessoas candidatas de uma oferta de curso e ocupa as vagas dela com quem a escolheu como 1ª opção.</summary>
internal static class ClassificacaoNaOferta
{
    /// <summary>A ordem única da oferta, com a 1ª e a 2ª opção juntas. Quem foi eliminado não entra.</summary>
    internal static OrdemDaOferta Ordenar(RegrasDaClassificacaoDoProcesso regras, IReadOnlyList<ParticipacaoNaOferta> participacoes) =>
        OrdenacaoDosCandidatos.Ordenar(
            [.. participacoes.Where(static participacao => participacao.Nota is not null).Select(participacao => Candidato(regras.Escolha.EtapaId, participacao))],
            regras.CriteriosDesempate);

    /// <param name="ordem">A ordem que <see cref="Ordenar"/> devolveu para as mesmas participações.</param>
    internal static ClassificacaoDaOferta Classificar(
        RegrasDaClassificacaoDoProcesso regras, ConfiguracaoDistribuicaoVagas oferta, IReadOnlyList<ParticipacaoNaOferta> participacoes, OrdemCalculada ordem)
    {
        OcupacaoApurada ocupacao = Ocupar(regras, oferta, participacoes, ordem);
        return new(
            oferta.OfertaCursoOrigemId,
            [.. Classificadas(participacoes, ordem, ocupacao.Disputa), .. Eliminadas(participacoes)],
            VagasPorModalidade.Contar(regras.Vagas.Preenchimento!, oferta, ocupacao),
            ocupacao.Preenchidas,
            ocupacao.Disputa);
    }

    private static CandidatoNaOferta Candidato(Guid etapaId, ParticipacaoNaOferta participacao) => new(
        participacao.Inscricao.InscricaoId,
        participacao.Inscricao.NumeroInscricao,
        participacao.Nota!.Valor,
        participacao.Edicoes!.Usada!.Comparada.Edicao.Areas.ToDictionary(static area => area.AreaCodigo, static area => area.Nota, StringComparer.Ordinal),
        new Dictionary<Guid, decimal> { [etapaId] = participacao.Nota.Valor },
        participacao.Inscricao.DataDeNascimento,
        participacao.Inscricao.Dados);

    // As posições continuam as da ordem única: a ocupação usa só a sequência e os empates.
    private static OcupacaoApurada Ocupar(
        RegrasDaClassificacaoDoProcesso regras, ConfiguracaoDistribuicaoVagas oferta, IReadOnlyList<ParticipacaoNaOferta> participacoes, OrdemCalculada ordem)
    {
        Dictionary<Guid, IReadOnlySet<string>> daPrimeiraOpcao = participacoes
            .Where(static participacao => participacao.NumeroDaOpcao == 1)
            .ToDictionary(static participacao => participacao.Inscricao.InscricaoId, ModalidadesNa);
        OrdemCalculada soDaPrimeiraOpcao = new([.. ordem.Posicoes.Where(posicao => daPrimeiraOpcao.ContainsKey(posicao.InscricaoId))]);
        return OcupacaoApurada.De(OcupacaoDaOferta.Ocupar(regras.Vagas, oferta.OfertaCursoOrigemId, soDaPrimeiraOpcao, daPrimeiraOpcao));
    }

    private static IReadOnlySet<string> ModalidadesNa(ParticipacaoNaOferta participacao) =>
        participacao.Inscricao.ModalidadesPorOferta.GetValueOrDefault(participacao.OfertaCursoOrigemId, new HashSet<string>());

    private static IEnumerable<ParticipacaoNaClassificacao> Classificadas(
        IReadOnlyList<ParticipacaoNaOferta> participacoes, OrdemCalculada ordem, VagasEmDisputa? disputa)
    {
        HashSet<Guid> emDisputa = [.. disputa?.Inscricoes ?? []];
        return ordem.Posicoes.Join(participacoes, static posicao => posicao.InscricaoId, static participacao => participacao.Inscricao.InscricaoId,
            (posicao, participacao) => Resultado(participacao, posicao, emDisputa.Contains(posicao.InscricaoId)));
    }

    private static IEnumerable<ParticipacaoNaClassificacao> Eliminadas(IReadOnlyList<ParticipacaoNaOferta> participacoes) =>
        participacoes.Where(static participacao => participacao.Nota is null)
            .OrderBy(static participacao => participacao.Inscricao.NumeroInscricao, StringComparer.Ordinal)
            .Select(static participacao => Resultado(participacao, null, emDisputa: false));

    private static ParticipacaoNaClassificacao Resultado(ParticipacaoNaOferta participacao, PosicaoNaOrdem? posicao, bool emDisputa) =>
        new(participacao.Inscricao.InscricaoId, participacao.NumeroDaOpcao, participacao.Edicoes!, participacao.Nota, posicao, emDisputa);
}
