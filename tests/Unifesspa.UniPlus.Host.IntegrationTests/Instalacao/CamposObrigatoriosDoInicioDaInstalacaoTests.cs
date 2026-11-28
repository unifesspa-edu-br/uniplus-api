namespace Unifesspa.UniPlus.Host.IntegrationTests.Instalacao;

using System.Net;

using AwesomeAssertions;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Assertions;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;

/// <summary>
/// O início da instalação pelo host real: a lista de gestores e o tamanho do PDF ausentes ou nulos são recusados como campo
/// obrigatório, junto das demais recusas; a lista informada vazia, com um ou com mais de dois gestores segue recusada como
/// gestores inválidos; o pedido completo segue aceito; quem não tem o papel é recusado antes da conferência do corpo.
/// </summary>
[Collection(MonolitoDaInstalacaoCollection.Name)]
public sealed class CamposObrigatoriosDoInicioDaInstalacaoTests : InstalacaoTestBase
{
    private const string GestoresInvalidos = "uniplus.autorizacao.instalacao.gestores_invalidos";
    private const string DocumentoInvalido = "uniplus.autorizacao.instalacao.documento_invalido";

    // Marca o campo que o corpo omite; o valor nulo do corpo é o próprio null.
    private static readonly object Ausente = new();

    public CamposObrigatoriosDoInicioDaInstalacaoTests(MonolitoDaInstalacaoFixture fixture)
        : base(fixture)
    {
    }

    [Theory(DisplayName = "Instalação sem a lista de gestores, omitida ou nula, é recusada como obrigatória")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Iniciar_GestoresAusentes_RecusaObrigatorio(bool omitida)
    {
        await ResetarAsync();
        using HttpClient paulo = Cliente(Paulo);

        using HttpResponseMessage resposta = await EnviarAsync(paulo, HttpMethod.Post, Rota, Corpo(omitida ? Ausente : null, Numero, Pdf.Length));

        await RecusaDeCampoObrigatorioNoDominio.ConferirAsync(resposta, "gestores");
    }

    [Theory(DisplayName = "Instalação sem o tamanho do PDF, omitido ou nulo, é recusada como obrigatória")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Iniciar_TamanhoAusente_RecusaObrigatorio(bool omitido)
    {
        await ResetarAsync();
        using HttpClient paulo = Cliente(Paulo);

        using HttpResponseMessage resposta = await EnviarAsync(
            paulo, HttpMethod.Post, Rota, Corpo(new[] { Identidade(Diogo), Identidade(Isabella) }, Numero, omitido ? Ausente : null));

        await RecusaDeCampoObrigatorioNoDominio.ConferirAsync(resposta, "tamanhoDoPdf");
    }

    [Fact(DisplayName = "Instalação sem a lista de gestores, sem o tamanho e sem o número devolve as três recusas na mesma resposta")]
    public async Task Iniciar_VariosCamposAusentes_Acumula()
    {
        await ResetarAsync();
        using HttpClient paulo = Cliente(Paulo);

        using HttpResponseMessage resposta = await EnviarAsync(paulo, HttpMethod.Post, Rota, Corpo(Ausente, "  ", Ausente));

        await RecusaDeCampoObrigatorioNoDominio.ConferirRecusasAsync(
            resposta,
            ("gestores", RecusaDeCampoObrigatorioNoDominio.Code),
            ("numeroDoDocumento", DocumentoInvalido),
            ("tamanhoDoPdf", RecusaDeCampoObrigatorioNoDominio.Code));
    }

    [Fact(DisplayName = "Instalação com e-mail de gestor fora do domínio institucional e sem o tamanho do PDF devolve as duas recusas juntas")]
    public async Task Iniciar_EmailNaoInstitucionalETamanhoAusente_Acumula()
    {
        await ResetarAsync();
        using HttpClient paulo = Cliente(Paulo);
        object[] gestores =
        [
            new { emissor = TestAuthHandler.DefaultIssuer, contaId = Diogo.ContaId.ToString(), email = "gestor.fora@gmail.com", nome = Diogo.Username },
            Identidade(Isabella),
        ];

        using HttpResponseMessage resposta = await EnviarAsync(paulo, HttpMethod.Post, Rota, Corpo(gestores, Numero, Ausente));

        await RecusaDeCampoObrigatorioNoDominio.ConferirRecusasAsync(
            resposta,
            ("gestores", GestoresInvalidos),
            ("tamanhoDoPdf", RecusaDeCampoObrigatorioNoDominio.Code));
    }

    [Fact(DisplayName = "Instalação com tamanho do PDF zero informado segue recusada pela faixa")]
    public async Task Iniciar_TamanhoZero_RecusaPelaFaixa()
    {
        await ResetarAsync();
        using HttpClient paulo = Cliente(Paulo);

        using HttpResponseMessage resposta = await IniciarBrutoAsync(paulo, Diogo, Isabella, tamanho: 0);

        await RecusaDeCampoObrigatorioNoDominio.ConferirRecusasAsync(resposta, ("tamanhoDoPdf", DocumentoInvalido));
    }

    [Theory(DisplayName = "Instalação com a lista vazia, com um gestor ou com mais de dois segue recusada como gestores inválidos")]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    public async Task Iniciar_QuantidadeDiferenteDeDois_RecusaGestoresInvalidos(int quantidade)
    {
        await ResetarAsync();
        using HttpClient paulo = Cliente(Paulo);
        object[] gestores = [.. new[] { Diogo, Isabella, Betina }.Take(quantidade).Select(Identidade)];

        using HttpResponseMessage resposta = await EnviarAsync(paulo, HttpMethod.Post, Rota, Corpo(gestores, Numero, Pdf.Length));

        await RecusaDeCampoObrigatorioNoDominio.ConferirRecusasAsync(resposta, ("gestores", GestoresInvalidos));
    }

    [Fact(DisplayName = "Instalação com os dois gestores, o número e o tamanho do PDF continua aceita")]
    public async Task Iniciar_Completa_Aceita()
    {
        await ResetarAsync();
        using HttpClient paulo = Cliente(Paulo);

        using HttpResponseMessage resposta = await IniciarBrutoAsync(paulo, Diogo, Isabella);

        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
    }

    [Fact(DisplayName = "Quem não tem o papel de instalação é recusado antes da conferência do corpo")]
    public async Task Iniciar_SemPapel_RecusaAntesDaConferencia()
    {
        await ResetarAsync();
        using HttpClient semPapel = Cliente(Paulo, papel: false);

        using HttpResponseMessage resposta = await EnviarAsync(semPapel, HttpMethod.Post, Rota, Corpo(Ausente, Numero, Ausente));

        resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    private static Dictionary<string, object?> Corpo(object? gestores, string numero, object? tamanho)
    {
        Dictionary<string, object?> corpo = new() { ["numeroDoDocumento"] = numero };
        if (!ReferenceEquals(gestores, Ausente))
        {
            corpo["gestores"] = gestores;
        }

        if (!ReferenceEquals(tamanho, Ausente))
        {
            corpo["tamanhoDoPdf"] = tamanho;
        }

        return corpo;
    }
}
