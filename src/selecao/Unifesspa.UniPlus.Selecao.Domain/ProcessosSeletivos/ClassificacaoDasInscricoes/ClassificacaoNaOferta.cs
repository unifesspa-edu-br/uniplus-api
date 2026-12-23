namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ListaDeEspera;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OrdemDosCandidatos;

/// <summary>
/// Ordena as pessoas candidatas de uma oferta de curso, ocupa as vagas dela, primeiro com a 1ª e depois com a 2ª opção, e monta a lista de espera.
/// </summary>
internal static class ClassificacaoNaOferta
{
    /// <summary>A ordem única da oferta, com a 1ª e a 2ª opção juntas. Quem foi eliminado não entra.</summary>
    internal static OrdemDaOferta Ordenar(RegrasDaClassificacaoDoProcesso regras, IReadOnlyList<ParticipacaoNaOferta> participacoes) =>
        OrdenacaoDosCandidatos.Ordenar(
            [.. participacoes.Where(static participacao => participacao.Nota is not null).Select(participacao => Candidato(regras.Escolha.EtapaId, participacao))],
            regras.CriteriosDesempate);

    /// <param name="ordem">A ordem que <see cref="Ordenar"/> devolveu para as mesmas participações.</param>
    internal static OcupacaoApurada OcuparPelaPrimeiraOpcao(
        RegrasDaClassificacaoDoProcesso regras, ConfiguracaoDistribuicaoVagas oferta, IReadOnlyList<ParticipacaoNaOferta> participacoes, OrdemCalculada ordem)
    {
        (OrdemCalculada soDosConcorrentes, Dictionary<Guid, IReadOnlySet<string>> modalidades) =
            Concorrentes(participacoes.Where(static participacao => participacao.NumeroDaOpcao == 1), ordem);
        return OcupacaoApurada.De(OcupacaoDaOferta.Ocupar(regras.Vagas, oferta.OfertaCursoOrigemId, soDosConcorrentes, modalidades));
    }

    /// <summary>Oferece as vagas que sobraram a quem está sem vaga, como a regra do momento ocupou as da 1ª opção.</summary>
    /// <param name="semVaga">As pessoas de <see cref="SemVagaNaOpcao"/>.</param>
    /// <param name="anterior">A ocupação feita até aqui, sem disputa.</param>
    internal static OcupacaoApurada OcuparASobra(
        RegrasDaClassificacaoDoProcesso regras,
        ConfiguracaoDistribuicaoVagas oferta,
        IReadOnlyList<ParticipacaoNaOferta> semVaga,
        OrdemCalculada ordem,
        OcupacaoApurada anterior)
    {
        (OrdemCalculada soDosConcorrentes, Dictionary<Guid, IReadOnlySet<string>> modalidades) = Concorrentes(semVaga, ordem);
        return anterior.SeguidaDe(OcupacaoApurada.De(
            OcupacaoDaOferta.Ocupar(regras.Vagas, oferta.OfertaCursoOrigemId, soDosConcorrentes, modalidades, anterior.SemCandidato)));
    }

    /// <summary>Oferece as vagas que sobraram também a quem concorre nas modalidades de destino do quadro de remanejamento.</summary>
    /// <inheritdoc cref="OcuparASobra"/>
    internal static OcupacaoApurada RemanejarASobra(
        RegrasDaClassificacaoDoProcesso regras,
        ConfiguracaoDistribuicaoVagas oferta,
        IReadOnlyList<ParticipacaoNaOferta> semVaga,
        OrdemCalculada ordem,
        OcupacaoApurada anterior)
    {
        (OrdemCalculada soDosConcorrentes, Dictionary<Guid, IReadOnlySet<string>> modalidades) = Concorrentes(semVaga, ordem);
        return anterior.SeguidaDe(OcupacaoApurada.De(
            OcupacaoDaOferta.RemanejarASobra(regras.Vagas, oferta.OfertaCursoOrigemId, soDosConcorrentes, modalidades, anterior.SemCandidato)));
    }

    /// <param name="comVaga">Quem tem vaga em qualquer oferta do processo.</param>
    internal static IReadOnlyList<ParticipacaoNaOferta> SemVagaNaOpcao(
        IReadOnlyList<ParticipacaoNaOferta> participacoes, int numeroDaOpcao, IReadOnlySet<Guid> comVaga) =>
        [.. participacoes.Where(participacao => participacao.NumeroDaOpcao == numeroDaOpcao && participacao.Nota is not null
            && !comVaga.Contains(participacao.Inscricao.InscricaoId))];

    /// <param name="ordem">A ordem que <see cref="Ordenar"/> devolveu para as mesmas participações.</param>
    internal static ClassificacaoDaOferta Classificar(
        RegrasDaClassificacaoDoProcesso regras,
        ConfiguracaoDistribuicaoVagas oferta,
        IReadOnlyList<ParticipacaoNaOferta> participacoes,
        OrdemCalculada ordem,
        OcupacaoApurada ocupacao) => new(
            oferta.OfertaCursoOrigemId,
            [.. Classificadas(participacoes, ordem, ocupacao.Disputa), .. Eliminadas(participacoes)],
            VagasPorModalidade.Contar(regras.Vagas.Preenchimento!, oferta, ocupacao),
            ocupacao.Preenchidas,
            ocupacao.Disputa);

    /// <param name="ordem">A ordem inteira da oferta, a mesma da classificação.</param>
    /// <param name="comVaga">Quem tem vaga em qualquer oferta do processo.</param>
    internal static ResultadoDaListaDeEspera MontarListaDeEspera(
        RegrasDaClassificacaoDoProcesso regras,
        Guid ofertaCursoOrigemId,
        IReadOnlyList<ParticipacaoNaOferta> participacoes,
        OrdemCalculada ordem,
        IReadOnlySet<Guid> comVaga) =>
        ListaDeEsperaDaOferta.Montar(
            regras.Vagas, ofertaCursoOrigemId, ordem, comVaga,
            participacoes.ToDictionary(static participacao => participacao.Inscricao.InscricaoId, ModalidadesNa),
            participacoes.ToDictionary(static participacao => participacao.Inscricao.InscricaoId, static participacao => participacao.Inscricao.Opcoes));

    private static CandidatoNaOferta Candidato(Guid etapaId, ParticipacaoNaOferta participacao) => new(
        participacao.Inscricao.InscricaoId,
        participacao.Inscricao.NumeroInscricao,
        participacao.Nota!.Valor,
        participacao.Edicoes!.Usada!.Comparada.Edicao.Areas.ToDictionary(static area => area.AreaCodigo, static area => area.Nota, StringComparer.Ordinal),
        new Dictionary<Guid, decimal> { [etapaId] = participacao.Nota.Valor },
        participacao.Inscricao.DataDeNascimento,
        participacao.Inscricao.Dados);

    // As posições continuam as da ordem única: a ocupação usa só a sequência e os empates.
    private static (OrdemCalculada Ordem, Dictionary<Guid, IReadOnlySet<string>> Modalidades) Concorrentes(
        IEnumerable<ParticipacaoNaOferta> concorrentes, OrdemCalculada ordem)
    {
        Dictionary<Guid, IReadOnlySet<string>> modalidades = concorrentes
            .ToDictionary(static participacao => participacao.Inscricao.InscricaoId, ModalidadesNa);
        return (new([.. ordem.Posicoes.Where(posicao => modalidades.ContainsKey(posicao.InscricaoId))]), modalidades);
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
        new(participacao.Inscricao.InscricaoId, participacao.NumeroDaOpcao, [.. ModalidadesNa(participacao).Order(StringComparer.Ordinal)], participacao.Edicoes!,
            participacao.Nota, posicao, emDisputa);
}
