namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;

/// <summary>
/// A competência das bancas, dada pelas modalidades da convocação que cada uma atende. No mesmo lugar (a fase ou a etapa) e no
/// mesmo tipo, e na fase também no mesmo grupo de candidatos atendidos, as competências são iguais, e então as bancas julgam em
/// paralelo, ou não têm modalidade em comum; e toda modalidade oferecida pelo processo tem banca que a atenda, quando alguma banca
/// do grupo declara modalidades. As recusas de sobreposição saem antes das de cobertura, as das fases antes das das etapas.
/// </summary>
public static class ConferenciaDasCompetenciasDasBancas
{
    /// <summary>As bancas de um lugar, os grupos que elas formam e como uma causa da banca aponta o campo dela.</summary>
    private sealed record BancaComFiltro(BancaDeclarada Banca, FiltroDeModalidades Modalidades);

    private sealed record Lugar(
        IReadOnlyList<BancaComFiltro> Bancas, IReadOnlyList<GrupoDeCandidatosAtendidos> Grupos, bool Indeterminado, Func<BancaComFiltro, DomainError, FieldError> Localiza);

    /// <summary>A banca que conflita com outra de competência diferente que aparece antes dela, e o que as duas atendem em comum.</summary>
    private sealed record Conflito(BancaComFiltro Banca, BancaComFiltro Anterior, IReadOnlyList<string> EmComum);

    /// <summary>
    /// As causas de sobreposição e de cobertura das competências das bancas das fases e das etapas. A lista das bancas com parte
    /// recusada não tem a cobertura concluída: a banca recusada ainda pode atender a modalidade; as demais comparações seguem.
    /// </summary>
    public static IReadOnlyList<FieldError> Conferir(
        CronogramaDoProcesso cronograma, EtapasDoProcesso etapas, ConferenciasDasBancasPorChave conferenciasDasFases,
        ConferenciasDasBancasPorChave conferenciasDasEtapas, IReadOnlyList<string> modalidadesOferecidas)
    {
        ArgumentNullException.ThrowIfNull(cronograma);
        ArgumentNullException.ThrowIfNull(etapas);
        ArgumentNullException.ThrowIfNull(conferenciasDasFases);
        ArgumentNullException.ThrowIfNull(conferenciasDasEtapas);
        ArgumentNullException.ThrowIfNull(modalidadesOferecidas);

        Lugar[] lugares = [.. cronograma.Fases.Select((fase, posicao) => DaFase(fase, posicao, conferenciasDasFases)),
            .. etapas.Etapas.Select((etapa, posicao) => DaEtapa(etapa, posicao, conferenciasDasEtapas))];

        return [.. lugares.SelectMany(Sobreposicoes), .. lugares.SelectMany(lugar => Coberturas(lugar, modalidadesOferecidas))];
    }

    private static Lugar DaFase(FaseDeclarada fase, int posicao, ConferenciasDasBancasPorChave conferencias) => new(
        [.. fase.Bancas.Declaradas.Select(banca => new BancaComFiltro(banca, conferencias.Da(banca.Chave).Filtro))],
        fase.Bancas.Grupos,
        fase.ParteRecusadaEm(FaseDeclarada.ListaDasBancasRequeridas),
        (banca, erro) => CronogramaDoProcesso.NaFase(posicao, Campo(FaseDeclarada.ListaDasBancasRequeridas, banca), erro));

    private static Lugar DaEtapa(EtapaDeclarada etapa, int posicao, ConferenciasDasBancasPorChave conferencias) => new(
        [.. etapa.Bancas.Declaradas.Select(banca => new BancaComFiltro(banca, conferencias.Da(banca.Chave).Filtro))],
        GrupoDeCandidatosAtendidos.Agrupar([.. etapa.Bancas.Declaradas.Select(static banca => (banca.Tipo.Codigo, (IReadOnlyList<string>)[]))]),
        etapa.ParteRecusadaEm(EtapaDeclarada.ListaDasBancas),
        (banca, erro) => EtapasDoProcesso.NaEtapa(posicao, Campo(EtapaDeclarada.ListaDasBancas, banca), erro));

    // Quem não declara modalidades não tem o campo no documento: a causa aponta a própria banca.
    private static string Campo(string lista, BancaComFiltro banca) =>
        banca.Modalidades.Declarado ? $"{lista}[{banca.Banca.Posicao}].modalidadesDaConvocacao" : $"{lista}[{banca.Banca.Posicao}]";

    private static IEnumerable<FieldError> Sobreposicoes(Lugar lugar) =>
        lugar.Grupos
            .SelectMany(grupo => ConflitosDoGrupo([.. grupo.Posicoes.Select(posicao => lugar.Bancas[posicao])]))
            .OrderBy(static conflito => conflito.Banca.Banca.Posicao)
            .Select(conflito => lugar.Localiza(conflito.Banca, RecusaDaSobreposicao(conflito)));

    // Cada competência diferente é comparada na primeira banca que a declara; a banca de competência já vista julga em paralelo com ela.
    private static IEnumerable<Conflito> ConflitosDoGrupo(IReadOnlyList<BancaComFiltro> bancas)
    {
        List<BancaComFiltro> competencias = [];
        foreach (BancaComFiltro banca in bancas.Where(banca => !competencias.Exists(vista => vista.Modalidades.MesmaCompetencia(banca.Modalidades))))
        {
            BancaComFiltro? anterior = competencias.Find(vista => vista.Modalidades.EmComumCom(banca.Modalidades).Count > 0);
            if (anterior is not null)
            {
                yield return new Conflito(banca, anterior, anterior.Modalidades.EmComumCom(banca.Modalidades));
            }

            competencias.Add(banca);
        }
    }

    private static IEnumerable<FieldError> Coberturas(Lugar lugar, IReadOnlyList<string> modalidadesOferecidas) =>
        lugar.Indeterminado
            ? []
            : lugar.Grupos
                .Select(grupo => (IReadOnlyList<BancaComFiltro>)[.. grupo.Posicoes.Select(posicao => lugar.Bancas[posicao])])
                .Where(static bancas => bancas.Any(static banca => banca.Modalidades.Declarado))
                .SelectMany(bancas => modalidadesOferecidas
                    .Where(codigo => !bancas.Any(banca => banca.Modalidades.Atende(codigo)))
                    .Select(codigo => lugar.Localiza(bancas[0], RecusaDaCobertura(bancas[0], codigo))));

    private static DomainError RecusaDaSobreposicao(Conflito conflito) => new(
        BancaErrorCodes.CompetenciasSobrepostas,
        $"A banca '{conflito.Banca.Banca.Citacao}' atende modalidades da convocação que a banca '{conflito.Anterior.Banca.Citacao}' também atende ('{ModalidadesDaBanca.Citada(string.Join(", ", conflito.EmComum))}'), mas as duas listas de modalidades são diferentes. Para bancas do mesmo tipo na mesma fase ou etapa, escolha listas iguais ou sem modalidades em comum.");

    private static DomainError RecusaDaCobertura(BancaComFiltro banca, string codigo) => new(
        BancaErrorCodes.ModalidadeSemAtendimento,
        $"A modalidade da convocação '{ModalidadesDaBanca.Citada(codigo)}', oferecida pelo processo, não é atendida por nenhuma banca do grupo da banca '{banca.Banca.Citacao}', e as bancas do grupo declaram só outras modalidades. Inclua uma banca para cada modalidade do público sujeito a esta conferência ou análise.");
}
