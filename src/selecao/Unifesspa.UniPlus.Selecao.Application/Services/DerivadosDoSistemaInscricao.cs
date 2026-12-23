namespace Unifesspa.UniPlus.Selecao.Application.Services;

using System.Text.Json;

using Abstractions;

using Domain.Entities;
using Domain.Enums;
using Domain.ProcessosSeletivos.Dados;
using Domain.Services;
using Domain.ValueObjects;

using Kernel.Results;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// Calcula no servidor os dados que <c>Unifesspa.UniPlus.Regras.Services.DerivadosDoSistema</c>
/// declara (ADR-0136, UNI-REQ-0075): <c>FAIXA_ETARIA</c>, da data de nascimento e da data de
/// referência CONGELADA na publicação; <c>UF_RESIDENCIA</c>/<c>MUNICIPIO_RESIDENCIA</c>, do
/// endereço residencial, só depois de conferido no Geo — nenhum pressuposto de
/// elegibilidade enviado pelo candidato é aceito, mesmo que ele mande os três dados na resposta.
/// </summary>
public static class DerivadosDoSistemaInscricao
{
    public static readonly IReadOnlyDictionary<string, DefinicaoDaResposta> DefinicoesDasRespostas = new Dictionary<string, DefinicaoDaResposta>(StringComparer.Ordinal)
    {
        [IdadeNaDataDoEnvio] = new(TipoDoValorDeResposta.Numero, Multivalorado: false, Identificador: false),
        ["FAIXA_ETARIA"] = new(TipoDoValorDeResposta.Numero, Multivalorado: false, Identificador: false),
        [IdadeDoMembro.Idade] = new(TipoDoValorDeResposta.Numero, Multivalorado: false, Identificador: false),
        [IdadeDoMembro.Maioridade] = new(TipoDoValorDeResposta.SimOuNao, Multivalorado: false, Identificador: false),
        [UfDeResidencia] = new(TipoDoValorDeResposta.Opcao, Multivalorado: false, Identificador: false),
        ["MUNICIPIO_RESIDENCIA"] = new(TipoDoValorDeResposta.Municipio, Multivalorado: false, Identificador: false),
    };

    /// <summary>As definições das respostas do formulário e as dos derivados do sistema, para a avaliação saber quais valores são município.</summary>
    public static IReadOnlyDictionary<string, DefinicaoDaResposta> ComOsDerivados(IReadOnlyDictionary<string, DefinicaoDaResposta> definicoes)
    {
        ArgumentNullException.ThrowIfNull(definicoes);

        return new Dictionary<string, DefinicaoDaResposta>(definicoes, StringComparer.Ordinal)
            .Concat(DefinicoesDasRespostas.Where(d => !definicoes.ContainsKey(d.Key)))
            .ToDictionary(static d => d.Key, static d => d.Value, StringComparer.Ordinal);
    }

    public const string IdadeNaDataDoEnvio = "IDADE_NA_DATA_DO_ENVIO";

    /// <summary>O dado do endereço de que saem os derivados de residência.</summary>
    public const string EnderecoResidencial = "ENDERECO_RESIDENCIAL";

    /// <summary>O derivado com a UF do endereço residencial, gravado pela sigla.</summary>
    public const string UfDeResidencia = "UF_RESIDENCIA";

    private static readonly IReadOnlySet<string> SemDerivadosIndeterminados = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>Os derivados de residência: saem do endereço residencial e dependem do Geo.</summary>
    public static readonly IReadOnlySet<string> DadosDaResidencia =
        new HashSet<string>([UfDeResidencia, "MUNICIPIO_RESIDENCIA"], StringComparer.Ordinal);

    /// <summary>
    /// Calcula os derivados do envio. A residência sai do que o Geo resolveu pelo CEP do endereço residencial na conferência do
    /// endereço, a mesma consulta, e nunca do que o candidato declarou. O endereço que a conferência não confirmou — recusado, ou
    /// com o Geo fora do ar — não recusa aqui: os derivados de residência ficam indeterminados, e a recusa do endereço, quando há,
    /// é da conferência dele. A data de nascimento que não é uma data não gera faixa etária: a recusa é da forma do corpo.
    /// </summary>
    /// <param name="respostas">As respostas do estado final do envio, inclusive o endereço residencial já recusado.</param>
    /// <param name="enderecos">O que a conferência dos endereços apurou.</param>
    public static DerivadosCalculados Calcular(
        IReadOnlyDictionary<string, JsonElement> respostas, IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado> datas, ConferenciaDosEnderecos enderecos, DateOnly? diaDaIdade, FormularioDaInscricao? anterior = null)
    {
        ArgumentNullException.ThrowIfNull(respostas);
        ArgumentNullException.ThrowIfNull(enderecos);

        Dictionary<string, JsonElement> valores = new(StringComparer.Ordinal);
        Dictionary<string, string> nomes = new(StringComparer.Ordinal);

        if (FaixaEtaria(respostas, ReferenciaDaFaixaEtaria(datas, anterior), anterior) is { } idade)
        {
            valores["FAIXA_ETARIA"] = JsonSerializer.SerializeToElement(idade);
        }
        AcrescentarIdadeCalculada(valores, IdadeNaDataDoEnvio, respostas, diaDaIdade);

        return ResidenciaPreservada(respostas, anterior, valores, nomes) ?? CalcularResidencia(respostas, enderecos, valores, nomes);
    }

    private static DerivadosCalculados? ResidenciaPreservada(IReadOnlyDictionary<string, JsonElement> respostas,
        FormularioDaInscricao? anterior, Dictionary<string, JsonElement> valores, Dictionary<string, string> nomes)
    {
        if (anterior is null || !DependenciaPreservada(EnderecoResidencial, respostas, anterior)
            || !anterior.Derivados.TryGetValue(UfDeResidencia, out JsonElement uf)
            || !anterior.Derivados.TryGetValue("MUNICIPIO_RESIDENCIA", out JsonElement municipio)
            || !ValorDeMunicipio.TentarLer(municipio, out string codigo, out string? nome) || nome is null)
            return null;

        valores[UfDeResidencia] = uf;
        valores["MUNICIPIO_RESIDENCIA"] = JsonSerializer.SerializeToElement(codigo);
        nomes["MUNICIPIO_RESIDENCIA"] = nome;
        return new(valores, nomes, SemDerivadosIndeterminados, GeoIndisponivel: null);
    }

    private static bool DependenciaPreservada(string codigo, IReadOnlyDictionary<string, JsonElement> respostas, FormularioDaInscricao anterior) =>
        respostas.TryGetValue(codigo, out JsonElement declarada) && anterior.Preenchimento.Respostas.TryGetValue(codigo, out JsonElement gravada)
        && JsonElement.DeepEquals(declarada, gravada);

    private static void AcrescentarIdadeCalculada(Dictionary<string, JsonElement> valores, string codigo,
        IReadOnlyDictionary<string, JsonElement> respostas, DateOnly? dia)
    {
        if (FaixaEtaria(respostas, dia) is { } idade) valores[codigo] = JsonSerializer.SerializeToElement(idade);
    }

    private static DerivadosCalculados CalcularResidencia(
        IReadOnlyDictionary<string, JsonElement> respostas, ConferenciaDosEnderecos enderecos,
        Dictionary<string, JsonElement> valores, Dictionary<string, string> nomes)
    {
        if (!respostas.ContainsKey(EnderecoResidencial))
        {
            return new DerivadosCalculados(valores, nomes, SemDerivadosIndeterminados, GeoIndisponivel: null);
        }

        if (!enderecos.Resolvidos.TryGetValue(EnderecoResidencial, out CepResolvido? resolvido))
        {
            return new DerivadosCalculados(valores, nomes, DadosDaResidencia, enderecos.GeoIndisponivel);
        }

        valores["UF_RESIDENCIA"] = JsonSerializer.SerializeToElement(resolvido.Uf);
        valores["MUNICIPIO_RESIDENCIA"] = JsonSerializer.SerializeToElement(resolvido.CodigoIbge);
        nomes["MUNICIPIO_RESIDENCIA"] = resolvido.Cidade;
        return new DerivadosCalculados(valores, nomes, SemDerivadosIndeterminados, GeoIndisponivel: null);
    }

    /// <summary>
    /// Os derivados pedidos, como dados conhecidos para a avaliação fora do envio: só os de
    /// <paramref name="pedidos"/>, para não consultar o Geo sem necessidade; o que não se consegue
    /// apurar — resposta ausente, endereço incompleto, Geo que recusa ou não responde — fica
    /// indeterminado, sem recusar nada. Só o envio recusa.
    /// </summary>
    public static Task<IReadOnlyDictionary<string, DadoResolvido>> ApurarAsync(
        IReadOnlyDictionary<string, JsonElement> respostas,
        IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado> datas,
        IConferenciaEnderecoGeo conferencia,
        IReadOnlySet<string> pedidos,
        DateOnly? diaDaIdade, CancellationToken cancellationToken = default) =>
        ApurarAsync(respostas, datas, conferencia, pedidos, diaDaIdade, null, cancellationToken);

    internal static async Task<IReadOnlyDictionary<string, DadoResolvido>> ApurarAsync(
        IReadOnlyDictionary<string, JsonElement> respostas, IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado> datas,
        IConferenciaEnderecoGeo conferencia, IReadOnlySet<string> pedidos, DateOnly? diaDaIdade, FormularioDaInscricao? anterior, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(respostas);
        ArgumentNullException.ThrowIfNull(conferencia);
        ArgumentNullException.ThrowIfNull(pedidos);

        Dictionary<string, DadoResolvido> apurados = Idades(respostas, datas, pedidos, diaDaIdade, anterior);
        await ApurarResidenciaAsync(apurados, respostas, conferencia, pedidos, cancellationToken).ConfigureAwait(false);
        return apurados;
    }

    /// <summary>
    /// Os derivados pedidos da inscrição enviada, sem consulta externa: o gravado vale; a faixa etária que a inscrição não
    /// gravou se calcula da data de nascimento gravada e da data de referência de <paramref name="datas"/>; a residência só vale
    /// a gravada, e a idade na data do envio só a gravada, porque o dia do envio é a data dela. O resto fica indeterminado.
    /// </summary>
    /// <param name="datas">As datas de referência da versão que introduziu cada dado para a inscrição.</param>
    public static IReadOnlyDictionary<string, DadoResolvido> DaInscricaoEnviada(
        FormularioDaInscricao gravado, IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado> datas, IReadOnlySet<string> pedidos)
    {
        ArgumentNullException.ThrowIfNull(gravado);
        ArgumentNullException.ThrowIfNull(datas);
        ArgumentNullException.ThrowIfNull(pedidos);

        DateOnly? diaDaIdade = gravado.DatasDeReferenciaDosDerivados.TryGetValue(IdadeNaDataDoEnvio, out DateOnly dia) ? dia : null;
        Dictionary<string, DadoResolvido> apurados = Idades(gravado.Preenchimento.Respostas, datas, pedidos, diaDaIdade, gravado);
        foreach ((string dado, DadoResolvido resolvido) in ResidenciaGravada(gravado.Derivados, pedidos)) apurados[dado] = resolvido;
        return apurados;
    }

    /// <summary>
    /// A faixa etária que <see cref="DaInscricaoEnviada"/> calculou porque a inscrição não a gravou, com a data de referência
    /// usada: é o primeiro cálculo do dado, gravado pelo ato que precisar dele (ADR-0181). Vazio quando a inscrição já a gravou
    /// ou quando não se calculou.
    /// </summary>
    public static IReadOnlyList<DadoCalculadoAGravar> CalculadosSemGravacao(
        RespostasLidasParaOEnquadramento lida, IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado> datas, IReadOnlyDictionary<string, DadoResolvido> apurados)
    {
        ArgumentNullException.ThrowIfNull(lida);
        ArgumentNullException.ThrowIfNull(datas);
        ArgumentNullException.ThrowIfNull(apurados);

        return !lida.Formulario.Derivados.ContainsKey("FAIXA_ETARIA") && ReferenciaDaFaixaEtaria(datas, lida.Formulario) is { } data
            && apurados.GetValueOrDefault("FAIXA_ETARIA") is { Estado: EstadoDado.Resolvido, Valor: { } valor }
                ? [new DadoCalculadoAGravar(lida.InscricaoId, lida.Revisao, "FAIXA_ETARIA", valor, data)] : [];
    }

    private static Dictionary<string, DadoResolvido> Idades(IReadOnlyDictionary<string, JsonElement> respostas,
        IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado> datas, IReadOnlySet<string> pedidos, DateOnly? diaDaIdade, FormularioDaInscricao? anterior)
    {
        Dictionary<string, DadoResolvido> apurados = new(StringComparer.Ordinal);
        AcrescentarFaixaEtaria(apurados, respostas, ReferenciaDaFaixaEtaria(datas, anterior), pedidos, anterior);
        AcrescentarIdadeNoEnvio(apurados, respostas, diaDaIdade, pedidos);
        return apurados;
    }

    private static async Task ApurarResidenciaAsync(Dictionary<string, DadoResolvido> apurados,
        IReadOnlyDictionary<string, JsonElement> respostas, IConferenciaEnderecoGeo conferencia,
        IReadOnlySet<string> pedidos, CancellationToken cancellationToken)
    {
        if (pedidos.Overlaps(DadosDaResidencia))
            AcrescentarResidencia(apurados, await ResidenciaAsync(respostas, conferencia, cancellationToken).ConfigureAwait(false));
    }

    internal static DateOnly? ReferenciaDaFaixaEtaria(IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado> datas, FormularioDaInscricao? anterior) =>
        anterior?.ReferenciaDaFaixaEtaria ?? datas.FirstOrDefault(static item => string.Equals(item.Dado, "FAIXA_ETARIA", StringComparison.Ordinal))?.Data;

    internal static bool IdadeCitada(ConfiguracaoAvaliavel configuracao) =>
        AvaliacaoDaInscricao.DerivadosDoSistemaCitados(configuracao).Contains(IdadeNaDataDoEnvio)
        || RecorteDoFormulario.DaDefinicaoInteira(configuracao.Definicao).Pressupostos.Contains(IdadeNaDataDoEnvio, StringComparer.Ordinal);

    internal static DateOnly? DiaDaIdade(Inscricao inscricao, DateOnly dia) =>
        inscricao.Formulario.DatasDeReferenciaDosDerivados.TryGetValue(IdadeNaDataDoEnvio, out DateOnly gravado)
            ? gravado : inscricao.EhRascunho ? dia : null;


    private static void AcrescentarFaixaEtaria(
        Dictionary<string, DadoResolvido> apurados, IReadOnlyDictionary<string, JsonElement> respostas,
        DateOnly? dataReferenciaDados, IReadOnlySet<string> pedidos, FormularioDaInscricao? anterior)
    {
        if (pedidos.Contains("FAIXA_ETARIA"))
        {
            apurados["FAIXA_ETARIA"] = FaixaEtaria(respostas, dataReferenciaDados, anterior) is { } idade
                ? DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(idade))
                : DadoResolvido.Indeterminado();
        }
    }

    private static void AcrescentarIdadeNoEnvio(
        Dictionary<string, DadoResolvido> apurados, IReadOnlyDictionary<string, JsonElement> respostas,
        DateOnly? dia, IReadOnlySet<string> pedidos)
    {
        if (pedidos.Contains(IdadeNaDataDoEnvio))
        {
            apurados[IdadeNaDataDoEnvio] = FaixaEtaria(respostas, dia) is { } idade
                ? DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(idade))
                : DadoResolvido.Indeterminado();
        }
    }

    private static void AcrescentarResidencia(Dictionary<string, DadoResolvido> apurados, ResidenciaApurada residencia)
    {
        apurados["UF_RESIDENCIA"] = residencia.Conferida
            ? DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(residencia.Uf))
            : DadoResolvido.Indeterminado();
        apurados["MUNICIPIO_RESIDENCIA"] = residencia.Conferida
            ? DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(residencia.Codigo))
            : DadoResolvido.Indeterminado();
    }

    /// <summary>
    /// Os derivados de residência pedidos, como dados conhecidos, a partir dos que o envio gravou: a inscrição enviada não
    /// reconfere o endereço no Geo, porque o que ela diz da residência não muda com o Geo. O que o envio não gravou fica indeterminado.
    /// </summary>
    public static IReadOnlyDictionary<string, DadoResolvido> ResidenciaGravada(
        IReadOnlyDictionary<string, JsonElement> derivadosGravados, IReadOnlySet<string> pedidos)
    {
        ArgumentNullException.ThrowIfNull(derivadosGravados);
        ArgumentNullException.ThrowIfNull(pedidos);

        return DadosDaResidencia.Where(pedidos.Contains).ToDictionary(
            static f => f,
            f => derivadosGravados.TryGetValue(f, out JsonElement valor) ? DadoResolvido.Resolvido(valor) : DadoResolvido.Indeterminado(),
            StringComparer.Ordinal);
    }

    /// <summary>
    /// A idade na data de referência; nula quando não há o que apurar — sem data de referência, nenhuma regra do processo cita
    /// a faixa etária, sem data de nascimento não há idade, e a data inválida não gera idade.
    /// </summary>
    private static int? FaixaEtaria(IReadOnlyDictionary<string, JsonElement> respostas, DateOnly? dataReferenciaDados, FormularioDaInscricao? anterior = null)
    {
        if (anterior is not null && anterior.Derivados.TryGetValue("FAIXA_ETARIA", out JsonElement faixa)
            && DependenciaPreservada("DATA_NASCIMENTO", respostas, anterior))
            return faixa.GetInt32();

        return dataReferenciaDados is { } referencia
        && respostas.TryGetValue("DATA_NASCIMENTO", out JsonElement dataNascimentoElemento)
        && DiaDoCalendario.Ler(dataNascimentoElemento) is { } nascimento
            ? IdadeEmAnos(nascimento, referencia)
            : null;
    }

    /// <summary>
    /// A UF e o município do endereço residencial, só depois de conferidos no Geo, fora do envio. O endereço sem a cidade que a
    /// conferência exige, o que o Geo recusa e o que ele não confere por estar fora do ar ficam indeterminados.
    /// </summary>
    private static async Task<ResidenciaApurada> ResidenciaAsync(
        IReadOnlyDictionary<string, JsonElement> respostas, IConferenciaEnderecoGeo conferencia, CancellationToken cancellationToken)
    {
        if (!respostas.TryGetValue(EnderecoResidencial, out JsonElement enderecoElemento))
        {
            return ResidenciaApurada.Indeterminada;
        }

        if (!EnderecoDeclarado.TentarLer(enderecoElemento, out EnderecoDeclarado endereco)
            || endereco is not { CidadeCodigoIbge: { Length: > 0 } codigoIbge, CidadeUf: { Length: > 0 } uf })
        {
            return ResidenciaApurada.Indeterminada;
        }

        return await ConferirResidenciaAsync(endereco, codigoIbge, uf, conferencia, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<ResidenciaApurada> ConferirResidenciaAsync(
        EnderecoDeclarado endereco, string codigoIbge, string uf, IConferenciaEnderecoGeo conferencia, CancellationToken cancellationToken)
    {
        Result<string> conferido = endereco.CepSomenteDigitos is { } cep
            ? await conferencia.ConferirCepAsync(cep, codigoIbge, uf, cancellationToken).ConfigureAwait(false)
            : await conferencia.ConferirMunicipioAsync(codigoIbge, uf, cancellationToken).ConfigureAwait(false);
        return conferido.IsSuccess ? new ResidenciaApurada(uf, codigoIbge) : ResidenciaApurada.Indeterminada;
    }
    internal static int IdadeEmAnos(DateOnly nascimento, DateOnly referencia) => IdadeDoMembro.AnosCompletos(nascimento, referencia);
}

/// <summary>
/// Os derivados do envio: os valores, que são códigos; o nome que o Geo deu a cada derivado de município; os derivados de
/// residência que ficaram indeterminados; e o erro do Geo quando foi ele fora do ar que os deixou assim.
/// </summary>
public sealed record DerivadosCalculados(
    IReadOnlyDictionary<string, JsonElement> Valores,
    IReadOnlyDictionary<string, string> Nomes,
    IReadOnlySet<string> Indeterminados,
    DomainError? GeoIndisponivel)
{
    /// <summary>Nenhum derivado: o envio do formulário que não pergunta aquilo de que eles saem.</summary>
    public static DerivadosCalculados Nenhum { get; } = new(
        new Dictionary<string, JsonElement>(StringComparer.Ordinal), new Dictionary<string, string>(StringComparer.Ordinal),
        new HashSet<string>(StringComparer.Ordinal), GeoIndisponivel: null);

    /// <summary>Os derivados como a avaliação os recebe: o calculado com o valor, e o que não se apurou como indeterminado.</summary>
    public Dictionary<string, DadoResolvido> ComoDadosConhecidos()
    {
        Dictionary<string, DadoResolvido> dados = Valores.ToDictionary(static d => d.Key, static d => DadoResolvido.Resolvido(d.Value), StringComparer.Ordinal);
        foreach (string indeterminado in Indeterminados)
        {
            dados[indeterminado] = DadoResolvido.Indeterminado();
        }

        return dados;
    }
}

internal sealed record ResidenciaApurada(string? Uf, string? Codigo)
{
    public static ResidenciaApurada Indeterminada { get; } = new(null, null);

    public bool Conferida => Uf is not null;
}
