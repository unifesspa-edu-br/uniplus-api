namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Referencias;

using System.Text.Json;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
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
                .Concat(configuracao.Avaliacao.CriteriosDesempate.Any(static c => c.Parametros is ParametrosDesempateIdoso) ? ["FAIXA_ETARIA"] : []),
            CondicoesVivas(configuracao),
            derivacoes.SelectMany(static c => c.CodigosContribuidos));
    }

    /// <summary>
    /// Todo predicado vivo que cita dado por valor: gatilhos de exigência, regras dos itens,
    /// condições das regras de derivação, critérios de desempate por dado, condições dos termos e
    /// exibição das seções do formulário.
    /// </summary>
    internal static IEnumerable<(string Dado, JsonElement Valor)> CondicoesVivas(ConfiguracaoDeclarada configuracao) =>
        CondicoesVivasComOperador(configuracao).Select(static c => (c.Dado, c.Valor));

    internal static IEnumerable<string> DadosCitados(ConfiguracaoDeclarada configuracao) =>
        CondicoesVivasComOperador(configuracao).Select(static condicao => condicao.Dado)
            .Concat(configuracao.Avaliacao.CriteriosDesempate.Any(static criterio => criterio.Parametros is ParametrosDesempateIdoso)
                ? ["FAIXA_ETARIA"] : []);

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
            .Concat(configuracao.Coleta.Formularios.SelectMany(static f => f.Paginas).SelectMany(static e => e.Condicoes).Select(static c => (c.Dado, c.Operador, c.Valor)));

    /// <summary>
    /// Um gatilho DNF sobre um
    /// dado categórico dinâmico (<c>MODALIDADE</c>, <c>CONDICAO_ATENDIMENTO</c>) referencia
    /// um valor por CÓDIGO — nunca por Guid, diferente de <c>FaseCronograma</c>. Isso
    /// permite checagem precisa (não o guard coarse de <c>FaseCronograma.ReferenciadaPorExigenciaViva</c>):
    /// só invalida quando o novo conjunto de códigos ofertados realmente deixaria de conter
    /// um valor hoje referenciado por uma condição viva — redefinir preservando (ou
    /// ampliando) a oferta é sempre aceito.
    /// </summary>
    internal static bool ReferenciaDinamicaSeriaInvalidada(ConfiguracaoDeclarada configuracao, string dado, HashSet<string> novosCodigosValidos)
    {
        // Uma opção removida que qualquer predicado vivo ainda cita faria o edital congelar uma
        // condição que nunca se satisfaz.
        foreach ((string dadoCitado, JsonElement valor) in CondicoesVivas(configuracao))
        {
            if (!string.Equals(dadoCitado, dado, StringComparison.Ordinal))
            {
                continue;
            }

            if (ContemValorRemovido(valor, novosCodigosValidos)) return true;
        }

        return false;
    }
    private static bool ContemValorRemovido(JsonElement valor, HashSet<string> novosCodigosValidos)
    {
        IEnumerable<string?> valores = valor.ValueKind == JsonValueKind.Array
            ? valor.EnumerateArray().Select(static v => v.GetString())
            : [valor.ValueKind == JsonValueKind.String ? valor.GetString() : null];
        return valores.Any(v => v is not null && !novosCodigosValidos.Contains(v));
    }

}
