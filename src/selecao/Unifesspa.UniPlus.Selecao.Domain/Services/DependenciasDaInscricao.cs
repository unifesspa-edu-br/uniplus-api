namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using System.Text.Json;

using Entities;

using Enums;

using Kernel.Results;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;

using ValueObjects;

internal static class DependenciasDaInscricao
{
    /// <summary>
    /// Os campos e os grupos da inscrição de que dependem os dados citados: os do candidato pelo
    /// fechamento das derivações e das condições de exibição, os de membro pelo grupo que os repete, e o
    /// grupo pelo qual as regras de comprovação se repetem, com o que decide se ele aparece e é exigido.
    /// </summary>
    internal static DependenciasDaAvaliacao DependenciasDe(ConfiguracaoAvaliavel configuracao, CitacoesDosGatilhos citacoes)
    {
        DefinicaoFormulario definicao = configuracao.Definicao;
        DefinicaoPagina[] paginasDaInscricao = [.. AvaliacaoDaInscricao.PaginasDaInscricao(configuracao)];
        FechamentoDasDependencias fechamento = Fechamento(definicao, AlvosDoFechamento(definicao, citacoes));
        HashSet<string> camposDaInscricao = CamposDaInscricao(paginasDaInscricao);
        HashSet<string> gruposDaInscricao = GruposDaInscricao(paginasDaInscricao);
        DefinicaoAgregado[] agregados = [.. definicao.Agregados
            .Where(a => fechamento.Agregados.Contains(a.Codigo) && gruposDaInscricao.Contains(a.GrupoCodigo))];
        (string Grupo, string Dado)[] deMembro = [.. citacoes.DeMembro.Where(m => gruposDaInscricao.Contains(m.Grupo))];
        string[] repetidos = [.. citacoes.Repetidos.Where(gruposDaInscricao.Contains)];
        return new DependenciasDaAvaliacao(
            DadosDasDependencias(fechamento, definicao, camposDaInscricao, agregados, deMembro),
            GruposDasDependencias(agregados, deMembro, repetidos));
    }

    private static string[] GruposDasDependencias(
        DefinicaoAgregado[] agregados, (string Grupo, string Dado)[] deMembro, string[] repetidos) =>
        [.. agregados.Select(static a => a.GrupoCodigo).Concat(deMembro.Select(static m => m.Grupo))
            .Concat(repetidos).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];

    private static HashSet<string> CamposDaInscricao(IEnumerable<DefinicaoPagina> paginas) =>
        new(paginas.SelectMany(static e => e.Itens).Select(static i => i.DadoCodigo), StringComparer.Ordinal);

    private static HashSet<string> GruposDaInscricao(IEnumerable<DefinicaoPagina> paginas) =>
        new(paginas.SelectMany(static e => e.Grupos).Select(static g => g.Codigo), StringComparer.Ordinal);

    private static string[] DadosDasDependencias(
        FechamentoDasDependencias fechamento, DefinicaoFormulario definicao, HashSet<string> camposDaInscricao,
        DefinicaoAgregado[] agregados, (string Grupo, string Dado)[] deMembro) =>
            [.. CamposAlcancados(fechamento, definicao)
                .Where(camposDaInscricao.Contains)
                .Concat(agregados.Select(static a => $"{a.GrupoCodigo}.{a.DadoDeMembro}"))
                .Concat(deMembro.Select(static m => $"{m.Grupo}.{m.Dado}"))
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)];

    /// <summary>
    /// De onde parte o conjunto de dependências das regras de documento: os dados do candidato que os gatilhos citam
    /// e o que decide se aparecem os grupos pelos quais as regras de comprovação se repetem.
    /// </summary>
    internal static IEnumerable<string> AlvosDoFechamento(DefinicaoFormulario definicao, CitacoesDosGatilhos citacoes)
    {
        Dictionary<string, IReadOnlyCollection<string>> condicoesDoGrupo = CondicoesDosGrupos(definicao);
        return citacoes.DoCandidato.Concat(citacoes.Repetidos.SelectMany(g => condicoesDoGrupo.GetValueOrDefault(g) ?? []));
    }

    /// <summary>
    /// Dependências das regras de documento: os dados do candidato que os gatilhos citam; os de membro — os subitens
    /// do grupo pelo qual as regras se repetem, que o gatilho lê de cada ocorrência —; e os grupos pelos
    /// quais essas regras de documento se repetem, cujas ocorrências dizem a quem se exige.
    /// </summary>
    internal sealed record CitacoesDosGatilhos(
        IReadOnlyCollection<string> DoCandidato,
        IReadOnlyCollection<(string Grupo, string Dado)> DeMembro,
        IReadOnlyCollection<string> Repetidos)
    {
        /// <summary>
        /// A idade e a maioridade citadas passam a ser de cada membro dos grupos que se repetem: não são perguntadas, e sem isso
        /// contariam como dado do candidato, sem levar à data de nascimento do membro.
        /// </summary>
        internal CitacoesDosGatilhos ComAIdadeDeCadaMembro()
        {
            string[] idades = [.. DoCandidato.Where(IdadeDoMembro.EhCalculado)];
            return this with
            {
                DoCandidato = [.. DoCandidato.Except(idades, StringComparer.Ordinal)],
                DeMembro = [.. DeMembro, .. Repetidos.SelectMany(grupo => idades.Select(idade => (grupo, idade)))],
            };
        }
    }

    /// <summary>
    /// O que os dados alcançam: as dependências das derivações e, de cada campo e agregado alcançado,
    /// o que decide se ele aparece e é exigido — a resposta que esconde o campo também muda a
    /// avaliação, pois a resposta escondida não é considerada.
    /// </summary>
    internal static FechamentoDasDependencias Fechamento(DefinicaoFormulario definicao, IEnumerable<string> citados)
    {
        Dictionary<string, IReadOnlyCollection<string>> condicoes = new(StringComparer.Ordinal);
        Dictionary<string, IReadOnlyCollection<string>> condicoesDoGrupo = CondicoesDosGrupos(definicao);
        PreencherCondicoes(definicao, condicoes, condicoesDoGrupo);

        return FechamentoDasDependencias.De(
            citados,
            definicao.Paginas.SelectMany(static e => e.Itens).Select(static i => i.DadoCodigo).ToHashSet(StringComparer.Ordinal),
            definicao.Derivacoes.ToDictionary(static d => d.CodigoDado, StringComparer.Ordinal),
            definicao.Agregados.ToDictionary(static a => a.Codigo, StringComparer.Ordinal),
            condicoes);
    }

    /// <summary>
    /// O que o fechamento pressupõe quando o dado calculado por opção de curso, como a modalidade da 2ª opção, entra junto com
    /// aquilo de que ele se calcula: quem o calcula é a avaliação por opção, que precisa das mesmas dependências da 1ª opção.
    /// </summary>
    internal static IReadOnlyList<string> PressupostosComAsOpcoesDeCurso(DefinicaoFormulario definicao, IEnumerable<string> citados)
        => Fechamento(definicao, AlvosComAsOpcoesDeCurso(definicao, citados)).Pressupostos;

    /// <summary>Os dados citados e as dependências dos calculados por opção de curso que eles alcançam.</summary>
    internal static IReadOnlySet<string> AlvosComAsOpcoesDeCurso(DefinicaoFormulario definicao, IEnumerable<string> citados)
    {
        HashSet<string> alvos = new(citados, StringComparer.Ordinal);
        int alcancados;
        do
        {
            alcancados = alvos.Count;
            IReadOnlyList<string> pressupostos = Fechamento(definicao, alvos).Pressupostos;
            alvos.UnionWith(pressupostos.Intersect(DerivadosDoSistema.CalculadosPorOpcaoDeCurso, StringComparer.Ordinal)
                .SelectMany(static dado => DerivadosDoSistema.Dependencias[dado]));
        }
        while (alvos.Count > alcancados);

        return alvos;
    }

    private static void PreencherCondicoes(
        DefinicaoFormulario definicao, Dictionary<string, IReadOnlyCollection<string>> condicoes,
        Dictionary<string, IReadOnlyCollection<string>> condicoesDoGrupo)
    {
        foreach (DefinicaoPagina pagina in definicao.Paginas)
        {
            IReadOnlyCollection<string> daSecao = pagina.Exibicao?.DadosCitados ?? [];
            foreach (DefinicaoItem item in pagina.Itens)
            {
                condicoes[item.DadoCodigo] = [.. daSecao, .. item.DadosCitados];
            }
        }

        foreach (DefinicaoAgregado agregado in definicao.Agregados)
        {
            condicoes[agregado.Codigo] = condicoesDoGrupo.GetValueOrDefault(agregado.GrupoCodigo) ?? [];
        }
    }

    /// <summary>
    /// Do que cada grupo depende para aparecer e ser exigido: a exibição da seção dele e as condições de
    /// exibição e de obrigatoriedade do próprio grupo.
    /// </summary>
    private static Dictionary<string, IReadOnlyCollection<string>> CondicoesDosGrupos(DefinicaoFormulario definicao) =>
        definicao.Paginas
            .SelectMany(static e => e.Grupos.Select(g => (Grupo: g, DaSecao: e.Exibicao?.DadosCitados ?? [])))
            .ToDictionary(
                static g => g.Grupo.Codigo,
                static g => (IReadOnlyCollection<string>)[.. g.DaSecao, .. g.Grupo.DadosDoCandidatoCitados],
                StringComparer.Ordinal);

    /// <summary>Os campos perguntados que o fechamento alcança, direto ou pelo derivado do sistema que se calcula deles.</summary>
    private static HashSet<string> CamposAlcancados(FechamentoDasDependencias fechamento, DefinicaoFormulario definicao)
    {
        HashSet<string> campos = new(fechamento.Perguntados, StringComparer.Ordinal);
        Queue<string> pendentes = new(fechamento.Pressupostos);
        HashSet<string> vistos = new(StringComparer.Ordinal);
        while (pendentes.TryDequeue(out string? dado))
        {
            if (!vistos.Add(dado) || !DerivadosDoSistema.Dependencias.TryGetValue(dado, out IReadOnlyList<string>? dependencias)) continue;
            FechamentoDasDependencias seguinte = Fechamento(definicao, dependencias);
            campos.UnionWith(seguinte.Perguntados);
            foreach (string pressuposto in seguinte.Pressupostos) pendentes.Enqueue(pressuposto);
        }

        return campos;
    }
}
