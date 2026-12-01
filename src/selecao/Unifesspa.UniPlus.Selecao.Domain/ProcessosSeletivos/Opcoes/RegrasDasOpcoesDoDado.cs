namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Opcoes;

using System.Globalization;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Leiautes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Referencias;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As regras da configuração das opções e dos limites de escolhas de um dado no processo. Cada regra é uma função;
/// a gravação por dado e a conferência da publicação chamam as mesmas. As recusas saem juntas, na ordem: forma e
/// origem, limites permitidos, ano e leiaute, valores dos limites, repetição, relações, referências e aplicação.
/// Uma recusa só impede a regra que lê o valor recusado.
/// </summary>
internal static class RegrasDasOpcoesDoDado
{
    internal const string CampoDoDado = "dadoCodigo";
    internal const string CampoDasOpcoes = "opcoes";
    internal const string CampoDaMinima = "quantidadeMinimaDeEscolhas";
    internal const string CampoDaMaxima = "quantidadeMaximaDeEscolhas";

    /// <summary>A mínima das edições do ENEM, que não é configurada (UNI-REQ-0439).</summary>
    internal const int MinimaDasEdicoesDoEnem = 1;

    /// <summary>Todas as recusas da configuração proposta para o dado, sem a completude, que só a publicação exige.</summary>
    internal static IReadOnlyList<FieldError> RecusasDaConfiguracao(
        ConfiguracaoDeclarada configuracao, OpcoesDoDado proposta, DadoDoCatalogoParaOpcoes? dado, CatalogoDeLeiautesDoInep leiautes,
        IReadOnlyList<RecusaDeUmaParte> recusasDeForma)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(proposta);
        ArgumentNullException.ThrowIfNull(leiautes);
        return ComporRecusas(configuracao, proposta, dado, leiautes, recusasDeForma);
    }

    private static IReadOnlyList<FieldError> ComporRecusas(
        ConfiguracaoDeclarada configuracao, OpcoesDoDado proposta, DadoDoCatalogoParaOpcoes? dado, CatalogoDeLeiautesDoInep leiautes,
        IReadOnlyList<RecusaDeUmaParte> recusasDeForma)
    {
        FieldError[] limitesRecusados = [.. LimitesSoEmDadoDeVariosValores(proposta, dado)];
        return [.. RecusasDasDeclaracoes(proposta, dado, leiautes, recusasDeForma, limitesRecusados),
            .. RecusasDasRelacoesEReferencias(configuracao, proposta, dado, recusasDeForma, limitesRecusados.Length == 0),
            .. EdicoesDoEnemPermitidasNoProcesso(configuracao, proposta.DadoCodigo)];
    }

    private static IEnumerable<FieldError> RecusasDasRelacoesEReferencias(
        ConfiguracaoDeclarada configuracao, OpcoesDoDado proposta, DadoDoCatalogoParaOpcoes? dado,
        IReadOnlyList<RecusaDeUmaParte> recusasDeForma, bool limitesLidos)
    {
        bool codigoRecusado = recusasDeForma.Any(static recusa => FormaDasOpcoes.RecusaDoCodigo(recusa.Causa));
        return [.. (limitesLidos ? MinimaCabeNaMaxima(proposta) : []),
            .. (limitesLidos && !codigoRecusado ? MaximaCabeNasOpcoes(proposta) : []),
            .. (codigoRecusado ? [] : OpcoesRetiradasSemReferencia(configuracao, proposta, dado?.Agregados ?? []))];
    }

    private static IEnumerable<FieldError> RecusasDasDeclaracoes(
        OpcoesDoDado proposta, DadoDoCatalogoParaOpcoes? dado, CatalogoDeLeiautesDoInep leiautes,
        IReadOnlyList<RecusaDeUmaParte> recusasDeForma, FieldError[] limitesRecusados) =>
    [
        .. recusasDeForma.Select(static recusa => recusa.Causa.NoCaminhoDoItem($"opcoes[{recusa.PosicaoNoDocumento}]")),
        .. OrigemDasOpcoesCompativel(proposta.DadoCodigo, dado), .. limitesRecusados,
        .. EdicoesComAnoELeiaute(proposta, leiautes, posicaoOriginal: true),
        .. (limitesRecusados.Length == 0 ? LimitesValidos(proposta) : []),
        .. CodigosSemRepeticao(proposta.Opcoes, posicaoOriginal: true),
    ];

    internal static IEnumerable<FieldError> OrigemDasOpcoesCompativel(string dadoCodigo, DadoDoCatalogoParaOpcoes? dado)
    {
        if (AtendimentoEspecializado.GereOpcoesDoDado(dadoCodigo))
        {
            return [Recusa(CampoDoDado, OpcoesDoDadoErrorCodes.GeridasPeloAtendimentoEspecializado, "As opções deste dado vêm do atendimento especializado; defina-as nele.")];
        }

        return dado is { OpcoesVemDoProcesso: true }
            ? []
            : [Recusa(CampoDoDado, OpcoesDoDadoErrorCodes.OrigemDasOpcoesIncompativel, "Este dado não admite opções declaradas pelo processo.")];
    }

    /// <summary>Dado fora do catálogo não corta esta regra: sem a quantidade de valores, não há o que conferir.</summary>
    internal static IEnumerable<FieldError> LimitesSoEmDadoDeVariosValores(OpcoesDoDado proposta, DadoDoCatalogoParaOpcoes? dado)
    {
        if (dado is not { AceitaVariosValores: false })
        {
            yield break;
        }

        const string Mensagem = "Os limites de escolhas só se aplicam a dados de vários valores.";
        if (proposta.QuantidadeMinimaDeEscolhas is not null) yield return Recusa(CampoDaMinima, OpcoesDoDadoErrorCodes.LimitesNaoPermitidos, Mensagem);
        if (proposta.QuantidadeMaximaDeEscolhas is not null) yield return Recusa(CampoDaMaxima, OpcoesDoDadoErrorCodes.LimitesNaoPermitidos, Mensagem);
    }

    /// <summary>O ano malformado não recebe também a recusa de falta de leiaute.</summary>
    internal static IEnumerable<FieldError> EdicoesComAnoELeiaute(OpcoesDoDado proposta, CatalogoDeLeiautesDoInep leiautes, bool posicaoOriginal = false)
    {
        if (!SaoEdicoesDoEnem(proposta.DadoCodigo))
        {
            return [];
        }

        return proposta.Opcoes.Select((opcao, posicao) => AnoDaEdicao(opcao.Codigo) is not { } ano
                ? Recusa(CampoDoCodigo(posicaoOriginal ? opcao.Ordem : posicao), EdicoesDoEnemErrorCodes.AnoDaEdicaoInvalido, "Informe o ano da edição com quatro algarismos.")
                : leiautes.AtendeEdicao(ano) ? null
                : Recusa(CampoDoCodigo(posicaoOriginal ? opcao.Ordem : posicao), EdicoesDoEnemErrorCodes.EdicaoSemLeiaute, "Não há leiaute de retorno do INEP disponível para esta edição."))
            .OfType<FieldError>();
    }

    internal static IEnumerable<FieldError> LimitesValidos(OpcoesDoDado proposta) =>
    [
        .. MinimaNaoNegativa(proposta), .. MaximaMaiorQueZero(proposta.QuantidadeMaximaDeEscolhas), .. MinimaDeclaradaNoEnem(proposta),
    ];

    internal static IEnumerable<FieldError> MinimaNaoNegativa(OpcoesDoDado proposta) =>
        !SaoEdicoesDoEnem(proposta.DadoCodigo) && proposta.QuantidadeMinimaDeEscolhas < 0
            ? [Recusa(CampoDaMinima, OpcoesDoDadoErrorCodes.QuantidadeMinimaInvalida, "A quantidade mínima de escolhas não pode ser negativa.")]
            : [];

    internal static IEnumerable<FieldError> MaximaMaiorQueZero(int? maxima) =>
        maxima < 1
            ? [Recusa(CampoDaMaxima, OpcoesDoDadoErrorCodes.QuantidadeMaximaInvalida, "A quantidade máxima de escolhas deve ser maior que zero.")]
            : [];

    /// <summary>A mínima das edições do ENEM é sempre 1; declará-la, com qualquer valor, é recusado.</summary>
    internal static IEnumerable<FieldError> MinimaDeclaradaNoEnem(OpcoesDoDado proposta) =>
        SaoEdicoesDoEnem(proposta.DadoCodigo) && proposta.QuantidadeMinimaDeEscolhas is not null
            ? [Recusa(CampoDaMinima, EdicoesDoEnemErrorCodes.QuantidadeMinimaNaoConfiguravel, "A quantidade mínima de edições do ENEM é sempre 1 e não pode ser configurada.")]
            : [];

    /// <summary>A partir da segunda ocorrência de um código, na posição recebida.</summary>
    internal static IEnumerable<FieldError> CodigosSemRepeticao(IReadOnlyList<OpcaoDoDado> opcoes, bool posicaoOriginal = false)
    {
        HashSet<string> vistos = new(StringComparer.Ordinal);
        for (int posicao = 0; posicao < opcoes.Count; posicao++)
        {
            if (!vistos.Add(opcoes[posicao].Codigo))
            {
                yield return Recusa(CampoDoCodigo(posicaoOriginal ? opcoes[posicao].Ordem : posicao), OpcoesDoDadoErrorCodes.CodigoRepetido, "Cada opção deve aparecer uma única vez.");
            }
        }
    }

    internal static IEnumerable<FieldError> RelacoesEntreLimitesEOpcoes(OpcoesDoDado proposta) =>
        [.. MinimaCabeNaMaxima(proposta), .. MaximaCabeNasOpcoes(proposta)];

    /// <summary>Só com as duas quantidades presentes e válidas; nas edições do ENEM a mínima é fixa.</summary>
    internal static IEnumerable<FieldError> MinimaCabeNaMaxima(OpcoesDoDado proposta) =>
        (SaoEdicoesDoEnem(proposta.DadoCodigo) ? proposta.QuantidadeMinimaDeEscolhas is null : proposta.QuantidadeMinimaDeEscolhas >= 0)
        && proposta.QuantidadeMaximaDeEscolhas is >= 1 and var maxima
        && MinimaEfetiva(proposta) > maxima
            ? [Recusa(CampoDaMinima, OpcoesDoDadoErrorCodes.QuantidadeMinimaMaiorQueMaxima, "A quantidade mínima não pode superar a máxima.")]
            : [];

    /// <summary>Conta as opções distintas, inclusive quando a lista está vazia.</summary>
    internal static IEnumerable<FieldError> MaximaCabeNasOpcoes(OpcoesDoDado proposta) =>
        proposta is { QuantidadeMaximaDeEscolhas: >= 1 and var maxima }
        && (SaoEdicoesDoEnem(proposta.DadoCodigo) || proposta.QuantidadeMinimaDeEscolhas is not null)
        && maxima > proposta.Opcoes.Select(static o => o.Codigo).Distinct(StringComparer.Ordinal).Count()
            ? [Recusa(CampoDaMaxima, OpcoesDoDadoErrorCodes.QuantidadeMaximaMaiorQueOpcoes, "A quantidade máxima não pode superar a quantidade de opções disponíveis.")]
            : [];

    /// <summary>
    /// As edições do ENEM só se configuram no processo de inscrição própria cuja classificação calcula a nota
    /// pelos pesos por área do ENEM (UNI-REQ-0439); a mesma condição serve à publicação e à classificação.
    /// </summary>
    internal static IEnumerable<FieldError> EdicoesDoEnemPermitidasNoProcesso(ConfiguracaoDeclarada configuracao, string dadoCodigo) =>
        SaoEdicoesDoEnem(dadoCodigo) && !ProcessoUsaEdicoesDoEnem(configuracao)
            ? [Recusa(CampoDoDado, EdicoesDoEnemErrorCodes.ConfiguracaoNaoPermitida, "As edições do ENEM exigem inscrição própria e cálculo local das notas do ENEM.")]
            : [];

    /// <summary>O processo usa as edições do ENEM: inscrição própria com cálculo local pelos pesos por área do ENEM.</summary>
    internal static bool ProcessoUsaEdicoesDoEnem(OrigemCandidatos origem, ConfiguracaoClassificacao? classificacao) =>
        origem == OrigemCandidatos.InscricaoPropria && classificacao is { CalculaPelosPesosPorAreaDoEnem: true };

    /// <summary>O processo usa as edições do ENEM, lido da configuração declarada; sem origem declarada, não usa.</summary>
    internal static bool ProcessoUsaEdicoesDoEnem(ConfiguracaoDeclarada configuracao) =>
        configuracao.Identidade.OrigemCandidatos is { } origem
        && ProcessoUsaEdicoesDoEnem(origem, configuracao.Avaliacao.Classificacao);

    /// <summary>Uma condição ou regra viva que cite uma opção retirada, do dado ou de um agregado dele, ficaria sem como se satisfazer.</summary>
    internal static IEnumerable<FieldError> OpcoesRetiradasSemReferencia(
        ConfiguracaoDeclarada configuracao, OpcoesDoDado proposta, IReadOnlyCollection<string> agregados)
    {
        HashSet<string> codigos = [.. proposta.Opcoes.Select(static o => o.Codigo)];
        bool referenciada = new[] { proposta.DadoCodigo }.Concat(agregados)
            .Any(dado => ReferenciasVivas.ReferenciaDinamicaSeriaInvalidada(configuracao, dado, codigos));
        return referenciada
            ? [Recusa(CampoDasOpcoes, OpcoesDoDadoErrorCodes.OpcaoAindaReferenciada, "Uma condição ou regra ainda usa uma opção retirada.")]
            : [];
    }

    /// <summary>
    /// O que falta para publicar: as opções e, no dado de vários valores, as quantidades. Nas edições do ENEM a mínima é fixa.
    /// Uma recusa por propriedade ausente.
    /// </summary>
    internal static IEnumerable<FieldError> OpcoesCompletasParaPublicar(OpcoesDoDado configurada, bool aceitaVariosValores)
    {
        ArgumentNullException.ThrowIfNull(configurada);
        const string Mensagem = "Complete a configuração de opções e limites deste dado antes de publicar.";
        if (configurada.Opcoes.Count == 0) yield return Recusa(CampoDasOpcoes, OpcoesDoDadoErrorCodes.ConfiguracaoIncompleta, Mensagem);
        if (aceitaVariosValores && !SaoEdicoesDoEnem(configurada.DadoCodigo) && configurada.QuantidadeMinimaDeEscolhas is null) yield return Recusa(CampoDaMinima, OpcoesDoDadoErrorCodes.ConfiguracaoIncompleta, Mensagem);
        if (aceitaVariosValores && configurada.QuantidadeMaximaDeEscolhas is null) yield return Recusa(CampoDaMaxima, OpcoesDoDadoErrorCodes.ConfiguracaoIncompleta, Mensagem);
    }

    /// <summary>A mínima que vale para o dado: 1 nas edições do ENEM; nos demais, a configurada, ou 0 quando não declarada.</summary>
    internal static int MinimaEfetiva(OpcoesDoDado configurada)
    {
        ArgumentNullException.ThrowIfNull(configurada);
        return SaoEdicoesDoEnem(configurada.DadoCodigo) ? MinimaDasEdicoesDoEnem : configurada.QuantidadeMinimaDeEscolhas ?? 0;
    }

    internal static bool SaoEdicoesDoEnem(string dadoCodigo) => string.Equals(dadoCodigo, EdicoesDoEnem.Dado, StringComparison.Ordinal);

    private static int? AnoDaEdicao(string codigo) =>
        codigo.Length == 4 && codigo.All(char.IsAsciiDigit) ? int.Parse(codigo, NumberStyles.None, CultureInfo.InvariantCulture) : null;

    private static string CampoDoCodigo(int posicao) => $"{CampoDasOpcoes}[{posicao}].codigo";

    private static FieldError Recusa(string campo, string codigo, string mensagem) => new(campo, new DomainError(codigo, mensagem));
}
