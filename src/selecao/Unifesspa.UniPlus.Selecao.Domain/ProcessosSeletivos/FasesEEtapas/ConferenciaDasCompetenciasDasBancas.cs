namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A competência das bancas, dada pelas modalidades da convocação que cada uma atende. No mesmo lugar (a fase ou a etapa) e no
/// mesmo tipo, e na fase também no mesmo grupo de candidatos atendidos, as competências são iguais, e então as bancas julgam em
/// paralelo, ou não têm modalidade em comum; e toda modalidade oferecida pelo processo tem banca que a atenda, quando todas as bancas
/// do grupo têm competência conhecida. As recusas de sobreposição saem antes das de cobertura, as das fases antes das das etapas.
/// </summary>
public static class ConferenciaDasCompetenciasDasBancas
{
    /// <summary>As bancas de um lugar, os grupos que elas formam e como uma causa da banca aponta o campo dela.</summary>
    private sealed record BancaComFiltro(BancaDeclarada Banca, FiltroDeModalidades Modalidades);

    private sealed record Lugar(
        IReadOnlyList<BancaComFiltro> Bancas, IReadOnlyList<GrupoDeCandidatosAtendidos> Grupos, bool Indeterminado, IReadOnlyList<string>? Publico, string Nome, Func<BancaComFiltro, DomainError, FieldError> Localiza, Func<DomainError, FieldError> LocalizaCobertura);

    /// <summary>A banca que conflita com outra de competência diferente que aparece antes dela, e o que as duas atendem em comum.</summary>
    private sealed record Conflito(BancaComFiltro Banca, BancaComFiltro Anterior, IReadOnlyList<string> EmComum);

    /// <summary>
    /// As causas de sobreposição e de cobertura das competências das bancas das fases e das etapas. A lista das bancas com parte
    /// recusada não tem a cobertura concluída: a banca recusada ainda pode atender a modalidade; as demais comparações seguem.
    /// </summary>
    public static IReadOnlyList<FieldError> Conferir(
        CronogramaDoProcesso cronograma, EtapasDoProcesso etapas, ConferenciasDasBancasPorChave conferenciasDasFases,
        ConferenciasDasBancasPorChave conferenciasDasEtapas, IReadOnlyList<string> modalidadesOferecidas, ConhecimentoDosDados? conhecimento = null,
        IReadOnlyDictionary<string, DadoDoCandidatoCitado>? catalogo = null)
    {
        ArgumentNullException.ThrowIfNull(cronograma);
        ArgumentNullException.ThrowIfNull(etapas);
        ArgumentNullException.ThrowIfNull(conferenciasDasFases);
        ArgumentNullException.ThrowIfNull(conferenciasDasEtapas);
        ArgumentNullException.ThrowIfNull(modalidadesOferecidas);
        return ConferirComPublicos(cronograma, etapas, conferenciasDasFases, conferenciasDasEtapas, modalidadesOferecidas,
            [.. etapas.Etapas.Select(etapa => Publico(etapa, modalidadesOferecidas, conhecimento, catalogo))]);
    }

    internal static IReadOnlyList<FieldError> ConferirComPublicos(
        CronogramaDoProcesso cronograma, EtapasDoProcesso etapas, ConferenciasDasBancasPorChave conferenciasDasFases,
        ConferenciasDasBancasPorChave conferenciasDasEtapas, IReadOnlyList<string> modalidadesOferecidas,
        IReadOnlyList<IReadOnlyList<string>?> publicosDasEtapas)
    {
        ArgumentNullException.ThrowIfNull(cronograma);
        ArgumentNullException.ThrowIfNull(etapas);
        ArgumentNullException.ThrowIfNull(conferenciasDasFases);
        ArgumentNullException.ThrowIfNull(conferenciasDasEtapas);
        ArgumentNullException.ThrowIfNull(modalidadesOferecidas);

        Lugar[] lugares = [.. cronograma.Fases.Select((fase, posicao) => DaFase(fase, posicao, conferenciasDasFases, modalidadesOferecidas)),
            .. etapas.Etapas.Select((etapa, posicao) => DaEtapa(etapa, posicao, conferenciasDasEtapas, publicosDasEtapas[posicao]))];

        return [.. lugares.SelectMany(Sobreposicoes), .. lugares.SelectMany(Excessos), .. lugares.SelectMany(Coberturas)];
    }

    private static Lugar DaFase(FaseDeclarada fase, int posicao, ConferenciasDasBancasPorChave conferencias, IReadOnlyList<string> publico) => new(
        [.. fase.Bancas.Declaradas.Select(banca => new BancaComFiltro(banca, conferencias.Da(banca.Chave).Filtro))],
        fase.Bancas.Grupos,
        fase.ParteRecusadaEm(FaseDeclarada.ListaDasBancasRequeridas), publico, $"fase '{fase.Citacao}'",
        (banca, erro) => CronogramaDoProcesso.NaFase(posicao, Campo(FaseDeclarada.ListaDasBancasRequeridas, banca), erro),
        erro => CronogramaDoProcesso.NaFase(posicao, FaseDeclarada.ListaDasBancasRequeridas, erro));

    private static Lugar DaEtapa(EtapaDeclarada etapa, int posicao, ConferenciasDasBancasPorChave conferencias,
        IReadOnlyList<string>? publico) => new(
        [.. etapa.Bancas.Declaradas.Select(banca => new BancaComFiltro(banca, conferencias.Da(banca.Chave).Filtro))],
        etapa.Bancas.Grupos,
        etapa.ParteRecusadaEm(EtapaDeclarada.ListaDasBancas), publico, $"etapa '{etapa.Nome}'",
        (banca, erro) => EtapasDoProcesso.NaEtapa(posicao, Campo(EtapaDeclarada.ListaDasBancas, banca), erro),
        erro => EtapasDoProcesso.NaEtapa(posicao, EtapaDeclarada.ListaDasBancas, erro));

    internal static IReadOnlyList<string>? Publico(EtapaDeclarada etapa, IReadOnlyList<string> oferta,
        ConhecimentoDosDados? conhecimento, IReadOnlyDictionary<string, DadoDoCandidatoCitado>? catalogo)
    {
        if (etapa.CondicaoDoPublico is null || etapa.ParteRecusadaEm("condicaoDoPublico") || conhecimento is null || catalogo is null) return null;
        if (etapa.CondicaoDoPublico.NasPosicoes.Any(posicao => !catalogo.TryGetValue(posicao.Condicao.Dado, out DadoDoCandidatoCitado? citado)
            || PublicoDeModalidadesDaEtapa.Descritor(citado.Dado) is null)) return null;
        if (CondicaoDoPublicoDaEtapa.Recusas(etapa.CondicaoDoPublico, "condicaoDoPublico").Any()) return null;
        FaseCronograma? fase = conhecimento.Cronograma.FirstOrDefault(fase => string.Equals(fase.Codigo, etapa.FaseCodigo, StringComparison.Ordinal));
        if (fase is null) return null;
        string dado = PublicoDeModalidadesDaEtapa.DadoDaModalidade(conhecimento, new PontoDeUso(fase, null));
        return PublicoDeModalidadesDaEtapa.Calcular(etapa.CondicaoDoPublico, oferta, dado, catalogo).Modalidades;
    }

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
        foreach (BancaComFiltro banca in bancas.Where(banca => banca.Modalidades.Declarado && !competencias.Exists(vista => vista.Modalidades.MesmaCompetencia(banca.Modalidades))))
        {
            BancaComFiltro? anterior = competencias.Find(vista => vista.Modalidades.EmComumCom(banca.Modalidades).Count > 0);
            if (anterior is not null)
            {
                yield return new Conflito(banca, anterior, anterior.Modalidades.EmComumCom(banca.Modalidades));
            }

            competencias.Add(banca);
        }
    }

    private static IEnumerable<FieldError> Excessos(Lugar lugar) => lugar.Publico is null ? [] :
        lugar.Bancas.Where(static banca => banca.Modalidades.Declarado)
            .SelectMany(banca => banca.Modalidades.Codigos.Select((codigo, posicao) => (codigo, posicao))
                .Where(par => !lugar.Publico.Contains(par.codigo, StringComparer.Ordinal))
                .Select(par => Excesso(lugar, banca, par.codigo, par.posicao)));

    private static FieldError Excesso(Lugar lugar, BancaComFiltro banca, string codigo, int posicao)
    {
        DomainError erro = new(BancaErrorCodes.ModalidadeForaDoPublico,
            $"A banca '{banca.Banca.Citacao}' declara a modalidade '{ModalidadesDaBanca.Citada(codigo)}', que não faz parte do público da {lugar.Nome}.");
        FieldError localizado = lugar.Localiza(banca, erro);
        return localizado with { Field = $"{localizado.Field}[{posicao}]" };
    }

    private static IEnumerable<FieldError> Coberturas(Lugar lugar) =>
        lugar.Indeterminado || lugar.Publico is null
            ? []
            : lugar.Grupos
                .Select(grupo => (IReadOnlyList<BancaComFiltro>)[.. grupo.Posicoes.Select(posicao => lugar.Bancas[posicao])])
                .Where(static bancas => bancas.All(static banca => banca.Modalidades.Declarado))
                .SelectMany(bancas => lugar.Publico
                    .Where(codigo => !bancas.Any(banca => banca.Modalidades.Atende(codigo)))
                    .Select(codigo => lugar.LocalizaCobertura(RecusaDaCobertura(lugar, codigo))));

    private static DomainError RecusaDaSobreposicao(Conflito conflito) => new(
        BancaErrorCodes.CompetenciasSobrepostas,
        $"A banca '{conflito.Banca.Banca.Citacao}' atende modalidades da convocação que a banca '{conflito.Anterior.Banca.Citacao}' também atende ('{ModalidadesDaBanca.Citada(string.Join(", ", conflito.EmComum))}'), mas as duas listas de modalidades são diferentes. Para bancas do mesmo tipo na mesma fase ou etapa, escolha listas iguais ou sem modalidades em comum.");

    private static DomainError RecusaDaCobertura(Lugar lugar, string codigo) => new(
        BancaErrorCodes.ModalidadeSemAtendimento,
        $"A modalidade da convocação '{ModalidadesDaBanca.Citada(codigo)}', não é atendida por nenhuma banca de um grupo da {lugar.Nome}. Inclua uma banca para cada modalidade do público sujeito a esta conferência ou análise.");
}
