namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Referencias;

using System.Text.Json;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public static class ReferenciasVivas
{
    /// <summary>
    /// Os dados do catálogo que a configuração usa — coletados, derivados por regra ou citados — e
    /// os valores citados ou contribuídos: o vínculo existente que a desativação de um dado ou valor
    /// preserva.
    /// </summary>
    public static VinculosDeDados Vinculos(ConfiguracaoDeclarada configuracao)
    {
        ArgumentNullException.ThrowIfNull(configuracao);

        IReadOnlyList<ConfiguracaoDerivacaoDado> derivacoes = configuracao.DerivacoesEfetivas();
        return VinculosDeDados.De(
            configuracao.Coleta.Campos.Select(static f => f.DadoCodigo).Concat(derivacoes.Select(static r => r.CodigoDado))
                .Concat(DadosDoDesempate(configuracao)),
            CondicoesVivas(configuracao),
            derivacoes.SelectMany(static c => c.CodigosContribuidos));
    }

    /// <summary>
    /// Todo predicado vivo que cita dado por valor: gatilhos de exigência, regras dos itens,
    /// condições das regras de derivação, critérios de desempate por dado, condições dos termos,
    /// exibição das seções do formulário, condições dos itens de conferência das bancas e
    /// enquadramentos das condições da regra de homologação das inscrições.
    /// </summary>
    internal static IEnumerable<(string Dado, JsonElement Valor)> CondicoesVivas(ConfiguracaoDeclarada configuracao) =>
        CondicoesVivasComOperador(configuracao).Select(static c => (c.Dado, c.Valor));

    internal static IEnumerable<string> DadosCitados(ConfiguracaoDeclarada configuracao) =>
        CondicoesVivasComOperador(configuracao).Select(static condicao => condicao.Dado)
            .Concat(DadosDoDesempate(configuracao));

    private static IEnumerable<string> DadosDoDesempate(ConfiguracaoDeclarada configuracao) =>
        configuracao.Avaliacao.CriteriosDesempate.SelectMany(static criterio => criterio.Parametros.DadosCitados());

    /// <summary>Todo predicado vivo que cita dado, com o operador de cada condição — a enumeração única das fontes.</summary>
    internal static IEnumerable<(string Dado, Operador Operador, JsonElement Valor)> CondicoesVivasComOperador(ConfiguracaoDeclarada configuracao) =>
        configuracao.Exigencias.DocumentosExigidos.SelectMany(static d => d.Condicoes).Select(static c => (c.Dado, c.Operador, c.Valor))
            .Concat(configuracao.Coleta.Itens.SelectMany(static f => f.Condicoes).Select(static c => (c.Dado, c.Operador, c.Valor)))
            .Concat(configuracao.Coleta.GruposColetados.SelectMany(static g => g.Condicoes).Select(static c => (c.Dado, c.Operador, c.Valor)))
            .Concat(configuracao.DerivacoesEfetivas().SelectMany(static r => r.Regras).SelectMany(static r => r.Condicoes)
                .Select(static c => (c.Dado, c.Operador, c.Valor)))
            .Concat(configuracao.Avaliacao.CriteriosDesempate.Select(static c => c.Parametros).OfType<ParametrosDesempatePredicadoDado>()
                .Select(static a => (a.Condicao.Dado, a.Condicao.Operador, a.Condicao.Valor)))
            .Concat(configuracao.Coleta.TermosExigidos.SelectMany(static t => t.Condicoes).Select(static c => (c.Dado, c.Operador, c.Valor)))
            .Concat(configuracao.Coleta.Formularios.SelectMany(static f => f.Paginas).SelectMany(static e => e.Condicoes).Select(static c => (c.Dado, c.Operador, c.Valor)))
            .Concat(CondicoesDasBancas(configuracao))
            .Concat(configuracao.Avaliacao.Etapas.SelectMany(static etapa => etapa.CondicaoDoPublico?.NasPosicoes ?? [])
                .Select(static item => (item.Condicao.Dado, item.Condicao.Operador, item.Condicao.Valor)))
            .Concat(CondicoesDaHomologacao(configuracao));

    private static IEnumerable<(string Dado, Operador Operador, JsonElement Valor)> CondicoesDaHomologacao(ConfiguracaoDeclarada configuracao) =>
        configuracao.Cronograma.CronogramaFases.Select(static fase => fase.RegraDeHomologacao).OfType<RegraDeHomologacaoDasInscricoes>()
            .SelectMany(static regra => regra.CondicoesDoEnquadramento())
            .Select(static condicao => (condicao.Dado, condicao.Operador, condicao.Valor));

    internal static IEnumerable<(string Dado, Operador Operador, JsonElement Valor)> CondicoesDasBancas(ConfiguracaoDeclarada configuracao) =>
        configuracao.Cronograma.CronogramaFases.SelectMany(static fase => fase.BancasRequeridas)
            .Select(banca => configuracao.Cronograma.ConferenciasDasBancas.Buscar(banca.Chave))
            .Concat(configuracao.Avaliacao.Etapas.SelectMany(static etapa => etapa.Bancas)
                .Select(banca => configuracao.Avaliacao.ConferenciasDasBancas.Buscar(banca.Chave)))
            .OfType<ConferenciaDaBancaDeclarada>().SelectMany(static banca => banca.Itens)
            .SelectMany(static item => item.Condicoes).Select(static condicao => condicao.ParaCondicaoDnf())
            .Select(static condicao => (condicao.Dado, condicao.Operador, condicao.Valor));

    /// <summary>
    /// Um gatilho DNF sobre um
    /// dado categórico dinâmico (<c>MODALIDADE</c>, <c>CONDICAO_ATENDIMENTO</c>) referencia
    /// um valor por CÓDIGO — nunca por Guid, diferente de <c>FaseCronograma</c>. Isso
    /// permite checagem precisa (não o guard coarse de <c>FaseCronograma.ReferenciadaPorExigenciaViva</c>):
    /// só invalida quando o novo conjunto de códigos ofertados realmente deixaria de conter
    /// um valor hoje referenciado por uma condição viva — redefinir preservando (ou
    /// ampliando) a oferta é sempre aceito.
    /// </summary>
    internal static bool ReferenciaDinamicaSeriaInvalidada(ConfiguracaoDeclarada configuracao, string dado, HashSet<string> novosCodigosValidos) =>
        PrimeiroValorRemovido(configuracao, dado, novosCodigosValidos) is not null;

    internal static string? PrimeiroValorRemovido(ConfiguracaoDeclarada configuracao, string dado, HashSet<string> novosCodigosValidos) =>
        CondicoesVivas(configuracao)
            .Where(condicao => string.Equals(condicao.Dado, dado, StringComparison.Ordinal))
            .SelectMany(static condicao => ValoresCitados(condicao.Valor))
            .FirstOrDefault(valor => !novosCodigosValidos.Contains(valor));

    private static IEnumerable<string> ValoresCitados(JsonElement valor) => valor.ValueKind switch
    {
        JsonValueKind.Array => valor.EnumerateArray().Select(static item => item.GetString()).OfType<string>(),
        JsonValueKind.String => [valor.GetString()!],
        _ => [],
    };
}
