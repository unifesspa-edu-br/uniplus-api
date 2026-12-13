namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using System.Globalization;

using Entities;

using Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>
/// A forma canônica das linhas de <see cref="EntradaDoPreliminar"/> que a fase e a etapa escrevem do mesmo
/// jeito: o par campo e valor, a referência de regra, os parâmetros do prazo de recurso, a regra de
/// deliberação da banca, os tipos de decisão declarados e a publicação de referência do recurso.
/// </summary>
internal static class LinhasDaEntradaDoPreliminar
{
    private const string FormatoDoNumero = "0.############################";

    internal static string Linha(string campo, object? valor) => $"{campo}={Valor(valor)}";

    internal static string Valor(object? valor) => valor switch
    {
        null => string.Empty,
        string texto => HashCanonicalComputer.NormalizeNfc(texto),
        bool booleano => booleano ? "true" : "false",
        DateTimeOffset instante => instante.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture),
        decimal numero => numero.ToString(FormatoDoNumero, CultureInfo.InvariantCulture),
        IFormattable formatavel => formatavel.ToString(null, CultureInfo.InvariantCulture),
        _ => throw new ArgumentOutOfRangeException(nameof(valor), valor, "O valor não tem forma canônica na entrada do preliminar."),
    };

    internal static IEnumerable<string> DaReferencia(string campo, ReferenciaRegra? regra) =>
        regra is null
            ? []
            : [Linha($"{campo}.codigo", regra.Codigo), Linha($"{campo}.versao", regra.Versao), Linha($"{campo}.hash", regra.Hash)];

    // O prazo da 2ª instância fica de fora: ele vale pela versão vigente quando o indeferimento é publicado ao candidato, e mudá-lo
    // não pode exigir ciclo novo do recurso da 1ª instância.
    internal static IEnumerable<string> DosParametrosDoRecurso(string campo, ParametrosRegraPrazoRecurso parametros) =>
    [
        Linha($"{campo}.prazoValor", parametros.PrazoDeInterposicao.Valor),
        Linha($"{campo}.prazoUnidade", parametros.PrazoDeInterposicao.Unidade.Codigo()),
        Linha($"{campo}.admiteInstanciaSuperior", parametros.AdmiteInstanciaSuperior),
        Linha($"{campo}.efeitoSuspensivo", parametros.EfeitoSuspensivo.Codigo()),
        Linha($"{campo}.quemPodeRecorrer", parametros.QuemPodeRecorrer.Codigo()),
        Linha($"{campo}.guardaDaVaga", parametros.GuardaDaVaga.Codigo()),
        Linha($"{campo}.formularioCodigo", parametros.FormularioCodigo?.Valor),
    ];

    /// <summary>Os procedimentos declarados do período: o tipo de decisão e o alvo identificam, e a regra congelada vale.</summary>
    internal static IEnumerable<string> DosProcedimentos(string campo, ProcedimentosDeRecurso procedimentos) =>
        procedimentos.Itens.SelectMany(procedimento => DaReferencia(
            $"{campo}.procedimentos[{Valor(procedimento.TipoDeDecisao.Codigo())}|{ChaveDoAlvo(procedimento.Alvo)}].regra", procedimento.Regra));

    private static string ChaveDoAlvo(AlvoDoProcedimentoDeRecurso? alvo) => alvo is null ? string.Empty : $"{alvo.Tipo}:{Valor(alvo.Valor)}";

    internal static IEnumerable<string> DaDeliberacao(string campo, RegraDeDeliberacao? regra) =>
        regra is null
            ? []
            :
            [
                Linha($"{campo}.modo", regra.Modo.Codigo()),
                Linha($"{campo}.integrantes", regra.Integrantes),
                Linha($"{campo}.suplentes", regra.Suplentes),
                Linha($"{campo}.quorum", regra.Quorum),
                Linha($"{campo}.criterio", regra.Criterio?.Codigo()),
                Linha($"{campo}.desempate", regra.Desempate?.Codigo()),
                Linha($"{campo}.encerramento", regra.Encerramento?.Codigo()),
                Linha($"{campo}.semUnanimidade", regra.SemUnanimidade?.Codigo()),
                .. DaComposicaoOpcional(campo, regra),
            ];

    private static IEnumerable<string> DaComposicaoOpcional(string campo, RegraDeDeliberacao regra) =>
    [
        .. regra.FaixaDeIntegrantes is { } faixa
            ? new[] { Linha($"{campo}.faixaDeIntegrantes.minimo", faixa.Minimo), Linha($"{campo}.faixaDeIntegrantes.maximo", faixa.Maximo) }
            : Array.Empty<string>(),
        .. regra.TemVicePresidente is { } vice ? new[] { Linha($"{campo}.temVicePresidente", vice) } : Array.Empty<string>(),
    ];

    /// <summary>Uma linha por tipo de decisão declarado: a mesma declaração em outra ordem dá as mesmas linhas.</summary>
    internal static IEnumerable<string> DosTiposDeDecisao(IEnumerable<TipoMotivoDeDecisao> tipos) =>
        tipos.Select(static tipo => Linha($"tiposDeDecisao[{Valor(tipo.Codigo())}]", true));

    /// <summary>
    /// O que a cópia do tipo decide no julgamento da banca: o papel, as duas marcas e os tipos de decisão que julga. O nome
    /// do cadastro só se exibe e o código segue a origem, então ficam de fora.
    /// </summary>
    internal static IEnumerable<string> DaCopiaDoTipo(string campo, TipoDeBancaCopiado tipo) =>
    [
        Linha($"{campo}.papel", tipo.Papel),
        Linha($"{campo}.exigeDuasOuMaisBancas", tipo.ExigeDuasOuMaisBancas),
        Linha($"{campo}.encerraRecursoNaPrimeiraInstancia", tipo.EncerraRecursoNaPrimeiraInstancia),
        .. tipo.TiposDeDecisaoJulgados.Select(julgado => Linha($"{campo}.tiposDeDecisaoJulgados[{Valor(julgado.Codigo())}]", true)),
    ];

    /// <summary>A publicação de referência do prazo, identificada pelo tipo de ato e pelo papel, sem usar o <c>Id</c>.</summary>
    internal static IEnumerable<string> DaPublicacaoDeReferencia(string campo, IEnumerable<IProdutoPublicado> produtos, Guid publicacaoDeReferenciaId)
    {
        IProdutoPublicado? publicacaoDeReferencia = PublicacaoDeReferencia(produtos, publicacaoDeReferenciaId);

        return [Linha($"{campo}.atoCodigo", publicacaoDeReferencia?.AtoCodigo), Linha($"{campo}.papel", publicacaoDeReferencia?.Papel)];
    }

    internal static IProdutoPublicado? PublicacaoDeReferencia(IEnumerable<IProdutoPublicado> produtos, Guid publicacaoDeReferenciaId) =>
        produtos.FirstOrDefault(p => p.Id == publicacaoDeReferenciaId);
}
