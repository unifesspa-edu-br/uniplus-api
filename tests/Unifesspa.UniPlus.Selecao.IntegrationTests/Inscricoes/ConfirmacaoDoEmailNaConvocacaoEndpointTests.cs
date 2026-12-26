namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Services.ConfirmacaoDoEmail;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

/// <summary>
/// O código que confirma o endereço da entrevista por videoconferência, pela borda. Endereços e pessoas fictícios;
/// nenhum e-mail é enviado.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed partial class ConfirmacaoDoEmailNaConvocacaoEndpointTests(CascadingFixture fixture)
{
    private const string Habilitacao = FormulariosDoProcessoDeTeste.Habilitacao;
    private const string NoGmail = "candidata.teste@gmail.com";
    private const string OutroNoGmail = "candidata.teste.entrevista@gmail.com";

    [Fact(DisplayName = "O código recebido confirma o endereço salvo, e o erro anterior fica contado")]
    public async Task Confirmar_ComOCodigoRecebido()
    {
        (CandidataInscritaDeTeste candidata, Guid convocacao) = await ConvocadaAsync(nameof(Confirmar_ComOCodigoRecebido));
        await using CandidataInscritaDeTeste descartada = candidata;
        EmailsPedidos emails = new();
        using HttpClient cliente = candidata.HostComServicos(servicos => ComPedido(servicos, "OPCIONAL", emails)).CreateClient();
        await SalvarOEnderecoAsync(candidata, convocacao);
        JsonElement pedido = await LerAsync(candidata.PedirCodigoDoEmailAsync(convocacao, Habilitacao, NoGmail, cliente));
        string codigo = emails.Codigo();
        await ConferirCodigoIncorretoAsync(candidata.ConfirmarEmailAsync(convocacao, Habilitacao, Errado(codigo), cliente));
        JsonElement confirmado = await LerAsync(candidata.ConfirmarEmailAsync(convocacao, Habilitacao, codigo, cliente));
        JsonElement deNovo = await LerAsync(candidata.ConfirmarEmailAsync(convocacao, Habilitacao, "abc", cliente)); // já confirmado: não confere

        new[] { pedido, confirmado, deNovo }.Select(Situacao).Should().Equal("AGUARDANDO_CONFIRMACAO", "CONFIRMADO", "CONFIRMADO");
        ConfirmacaoDoEmailDaBanca gravada = (await PedidosAsync(candidata)).Should().ContainSingle().Which;
        (gravada.TentativasRestantes, gravada.CodigoResumo).Should().Be((4, (byte[]?)null));
    }

    [Fact(DisplayName = "O e-mail do Gmail informado na inscrição vem sugerido no formulário da convocação")]
    public async Task Abrir_SugereOEmailDaInscricao()
    {
        const string DaInscricao = "candidata.teste.inscricao@gmail.com";
        await using CandidataInscritaDeTeste candidata = await CandidataInscritaDeTeste.CriarAsync(
            fixture, EnderecoDoGmailNaConvocacaoEndpointTests.ProcessoComOEndereco(nameof(Abrir_SugereOEmailDaInscricao)),
            new Dictionary<string, JsonElement> { ["EMAIL"] = JsonSerializer.SerializeToElement(DaInscricao) });
        Guid convocacao = (await candidata.ConvocarAsync("AC", candidata.InscricaoId))[0];

        JsonElement aberto = await LerAsync(candidata.AbrirAsync(convocacao, Habilitacao));

        aberto.GetProperty("confirmacaoDoEmail").GetProperty("enderecoSugerido").GetString().Should().Be(DaInscricao);
    }

    [Fact(DisplayName = "Dois pedidos ao mesmo tempo geram um só código, e o outro recebe 429 com Retry-After")]
    public async Task Pedir_DuasVezesAoMesmoTempo()
    {
        (CandidataInscritaDeTeste candidata, Guid convocacao) = await ConvocadaAsync(nameof(Pedir_DuasVezesAoMesmoTempo));
        await using CandidataInscritaDeTeste descartada = candidata;
        EmailsPedidos emails = new();
        using HttpClient cliente = candidata.HostComServicos(servicos => ComPedido(servicos, "OPCIONAL", emails)).CreateClient();

        HttpResponseMessage[] respostas = await Task.WhenAll(
            candidata.PedirCodigoDoEmailAsync(convocacao, Habilitacao, NoGmail, cliente),
            candidata.PedirCodigoDoEmailAsync(convocacao, Habilitacao, NoGmail, cliente));

        respostas.Select(static r => r.StatusCode).Should().BeEquivalentTo([HttpStatusCode.OK, HttpStatusCode.TooManyRequests]);
        respostas.Single(static r => r.StatusCode == HttpStatusCode.TooManyRequests).Headers.RetryAfter!.Delta
            .Should().BeGreaterThan(TimeSpan.Zero);
        (await PedidosAsync(candidata)).Should().ContainSingle();
        Array.ForEach(respostas, static r => r.Dispose());
    }

    [Fact(DisplayName = "Duas digitações erradas ao mesmo tempo gastam duas tentativas")]
    public async Task Confirmar_ErradoDuasVezesAoMesmoTempo()
    {
        (CandidataInscritaDeTeste candidata, Guid convocacao) = await ConvocadaAsync(nameof(Confirmar_ErradoDuasVezesAoMesmoTempo));
        await using CandidataInscritaDeTeste descartada = candidata;
        EmailsPedidos emails = new();
        using HttpClient cliente = candidata.HostComServicos(servicos => ComPedido(servicos, "OPCIONAL", emails)).CreateClient();
        await LerAsync(candidata.PedirCodigoDoEmailAsync(convocacao, Habilitacao, NoGmail, cliente));
        string errado = Errado(emails.Codigo());

        HttpResponseMessage[] respostas = await Task.WhenAll(
            candidata.ConfirmarEmailAsync(convocacao, Habilitacao, errado, cliente),
            candidata.ConfirmarEmailAsync(convocacao, Habilitacao, errado, cliente));

        respostas.Select(static r => r.StatusCode).Should().AllBeEquivalentTo(HttpStatusCode.UnprocessableEntity);
        (await PedidosAsync(candidata)).Single().TentativasRestantes.Should().Be(3);
        Array.ForEach(respostas, static r => r.Dispose());
    }

    [Fact(DisplayName = "Sem configuração o pedido responde 503 sem gravar, e o formulário é salvo e enviado")]
    public async Task Pedir_Indisponivel_NaoImpedeOEnvio()
    {
        (CandidataInscritaDeTeste candidata, Guid convocacao) = await ConvocadaAsync(nameof(Pedir_Indisponivel_NaoImpedeOEnvio));
        await using CandidataInscritaDeTeste descartada = candidata;

        await ConferirRecusaAsync(candidata.PedirCodigoDoEmailAsync(convocacao, Habilitacao, NoGmail),
            HttpStatusCode.ServiceUnavailable, "uniplus.selecao.confirmacao_do_email.indisponivel");
        await SalvarOEnderecoAsync(candidata, convocacao);
        await LerAsync(candidata.EnviarFormularioAsync(convocacao, Habilitacao, new { }, await ETagAsync(candidata, convocacao)));

        (await PedidosAsync(candidata)).Should().BeEmpty();
    }

    [Theory(DisplayName = "Com a confirmação obrigatória, o endereço digitado se confirma antes de enviar e de corrigir, sem rascunho")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Enviar_Obrigatorio_ExigeAConfirmacao(bool tentaEnviarAntes)
    {
        (CandidataInscritaDeTeste candidata, Guid convocacao) = await ConvocadaAsync(
            $"{nameof(Enviar_Obrigatorio_ExigeAConfirmacao)}-{tentaEnviarAntes}");
        await using CandidataInscritaDeTeste descartada = candidata;
        EmailsPedidos emails = new();
        using HttpClient cliente = candidata.HostComServicos(servicos => Obrigatorio(servicos, emails)).CreateClient();

        await ConfirmarEEnviarAsync((candidata, convocacao, cliente, emails), NoGmail, tentaEnviarAntes);
        await ConfirmarEEnviarAsync((candidata, convocacao, cliente, emails), OutroNoGmail, tentaEnviarAntes);

        (await PedidosAsync(candidata)).Should().HaveCount(2).And.OnlyContain(static c => c.ConfirmadoEm != null);
    }

    [Fact(DisplayName = "Outra pessoa inscrita não pede código nem confirma o endereço na convocação alheia")]
    public async Task ConvocacaoDeOutraPessoa_NaoExiste()
    {
        (CandidataInscritaDeTeste candidata, Guid convocacao) = await ConvocadaAsync(nameof(ConvocacaoDeOutraPessoa_NaoExiste));
        await using CandidataInscritaDeTeste descartada = candidata;
        EmailsPedidos emails = new();
        WebApplicationFactory<HostAssemblyMarker> host = candidata.HostComServicos(servicos => ComPedido(servicos, "OPCIONAL", emails));
        using HttpClient dona = host.CreateClient();
        using HttpClient outra = await candidata.InscreverOutraPessoaAsync(host);
        await LerAsync(candidata.PedirCodigoDoEmailAsync(convocacao, Habilitacao, NoGmail, dona));

        await ConferirConvocacaoNaoEncontradaAsync(candidata.PedirCodigoDoEmailAsync(convocacao, Habilitacao, OutroNoGmail, outra));
        await ConferirConvocacaoNaoEncontradaAsync(candidata.ConfirmarEmailAsync(convocacao, Habilitacao, emails.Codigo(), outra));

        ConfirmacaoDoEmailDaBanca gravada = (await PedidosAsync(candidata)).Should().ContainSingle().Which;
        (gravada.ConfirmadoEm, gravada.TentativasRestantes, gravada.CodigoResumo is null).Should().Be(((DateTimeOffset?)null, 5, false));
    }

    private static Task ConferirCodigoIncorretoAsync(Task<HttpResponseMessage> resposta) =>
        ConferirRecusaAsync(resposta, HttpStatusCode.UnprocessableEntity, "uniplus.selecao.confirmacao_do_email.codigo_incorreto");

    private static Task ConferirConvocacaoNaoEncontradaAsync(Task<HttpResponseMessage> resposta) =>
        ConferirRecusaAsync(resposta, HttpStatusCode.NotFound, "uniplus.selecao.preenchimento_da_convocacao.convocacao_nao_encontrada");

    private async Task<(CandidataInscritaDeTeste Candidata, Guid Convocacao)> ConvocadaAsync(string nome)
    {
        CandidataInscritaDeTeste candidata = await CandidataInscritaDeTeste.CriarAsync(
            fixture, EnderecoDoGmailNaConvocacaoEndpointTests.ProcessoComOEndereco(nome));
        Guid convocacao = (await candidata.ConvocarAsync("AC", candidata.InscricaoId))[0];
        return (candidata, convocacao);
    }

    // O endereço vai no corpo do pedido do código e no do envio: não precisa estar salvo nem enviado antes.
    private static async Task ConfirmarEEnviarAsync(
        (CandidataInscritaDeTeste Candidata, Guid Convocacao, HttpClient Cliente, EmailsPedidos Emails) quem,
        string endereco, bool tentaEnviarAntes)
    {
        if (tentaEnviarAntes)
        {
            await ConferirRecusaAsync(EnviarAsync(quem.Candidata, quem.Convocacao, endereco, quem.Cliente),
                HttpStatusCode.UnprocessableEntity, "uniplus.selecao.preenchimento_da_convocacao.email_nao_confirmado");
        }

        await LerAsync(quem.Candidata.PedirCodigoDoEmailAsync(quem.Convocacao, Habilitacao, endereco, quem.Cliente));
        await LerAsync(quem.Candidata.ConfirmarEmailAsync(quem.Convocacao, Habilitacao, quem.Emails.Codigo(), quem.Cliente));
        await LerAsync(EnviarAsync(quem.Candidata, quem.Convocacao, endereco, quem.Cliente));
    }

    private static async Task<HttpResponseMessage> EnviarAsync(
        CandidataInscritaDeTeste candidata, Guid convocacao, string endereco, HttpClient cliente) =>
        await candidata.EnviarFormularioAsync(convocacao, Habilitacao,
            new { respostas = new Dictionary<string, string> { [EnderecoDoGmail.CodigoDoDado] = endereco } },
            await ETagAsync(candidata, convocacao), cliente: cliente);

    private static void Obrigatorio(IServiceCollection servicos, EmailsPedidos emails)
    {
        ComPedido(servicos, "OBRIGATORIO", emails);
        // O segundo código sai logo depois do primeiro.
        servicos.PostConfigure<ConfirmacaoDoEmailDaBancaOptions>(static opcoes => opcoes.Intervalo = TimeSpan.Zero);
    }

    private static void ComPedido(IServiceCollection servicos, string pedido, EmailsPedidos emails)
    {
        servicos.PostConfigure<ConfirmacaoDoEmailDaBancaOptions>(opcoes => opcoes.PedidoDeConfirmacao = pedido);
        Type registro = servicos.Single(static s => s.ServiceType == typeof(IRegistroDePedidosDeEmail)).ImplementationType!;
        servicos.TrocarServicoDeTeste(ServiceDescriptor.Scoped<IRegistroDePedidosDeEmail>(provedor => new RegistroQueAnota(
            (IRegistroDePedidosDeEmail)ActivatorUtilities.CreateInstance(provedor, registro), emails)));
    }

    private static async Task SalvarOEnderecoAsync(CandidataInscritaDeTeste candidata, Guid convocacao) => await LerAsync(candidata.SalvarAsync(
        convocacao, Habilitacao, new { respostas = new Dictionary<string, string> { [EnderecoDoGmail.CodigoDoDado] = NoGmail } },
        await ETagAsync(candidata, convocacao)));

    private static Task<List<ConfirmacaoDoEmailDaBanca>> PedidosAsync(CandidataInscritaDeTeste candidata) => candidata.ConsultarAsync(
        db => db.Set<ConfirmacaoDoEmailDaBanca>().Where(c => c.InscricaoId == candidata.InscricaoId).ToListAsync());

    private static async Task<string> ETagAsync(CandidataInscritaDeTeste candidata, Guid convocacao) =>
        (await LerAsync(candidata.AbrirAsync(convocacao, Habilitacao))).GetProperty("eTag").GetString()!;

    private static string Situacao(JsonElement confirmacao) => confirmacao.GetProperty("situacao").GetProperty("codigo").GetString()!;

    private static string Errado(string codigo) => codigo == "00000000" ? "11111111" : "00000000";

    private static async Task<JsonElement> LerAsync(Task<HttpResponseMessage> pedido)
    {
        using HttpResponseMessage resposta = await pedido;
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        return JsonSerializer.Deserialize<JsonElement>(corpo);
    }

    private static async Task ConferirRecusaAsync(Task<HttpResponseMessage> pedido, HttpStatusCode status, string codigo)
    {
        using HttpResponseMessage resposta = await pedido;
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(status, corpo);
        corpo.Should().Contain(codigo).And.NotContain(NoGmail).And.NotContain(OutroNoGmail);
    }

    private sealed partial class EmailsPedidos
    {
        private readonly List<EnviarEmail> _emails = [];

        /// <summary>O pedido é gravado e a entrega não vai para a fila: o teste entrega ele mesmo.</summary>
        public bool SemEntrega { get; init; }

        public EnviarEmail Ultimo => _emails[^1];

        public void Anotar(IEnumerable<object> mensagens) => _emails.AddRange(mensagens.OfType<EnviarEmail>());

        /// <summary>O código do último e-mail, como a candidata o lê.</summary>
        public string Codigo() => Algarismos().Match(_emails[^1].CorpoTexto).Value;

        [GeneratedRegex("[0-9]{8}")]
        private static partial Regex Algarismos();
    }

    private sealed class RegistroQueAnota(IRegistroDePedidosDeEmail registro, EmailsPedidos emails) : IRegistroDePedidosDeEmail
    {
        public async Task<IReadOnlyList<object>> ConverterAsync(IEnumerable<object> mensagens, CancellationToken ct)
        {
            List<object> entrada = [.. mensagens];
            emails.Anotar(entrada);
            IReadOnlyList<object> saida = await registro.ConverterAsync(entrada, ct);
            return emails.SemEntrega ? [] : saida;
        }

        public Task<IReadOnlyList<EntregarEmail>> RegistrarAsync(IReadOnlyList<EnviarEmail> mensagens, CancellationToken ct) =>
            registro.RegistrarAsync(mensagens, ct);

        public Task<int> CancelarNaoIniciadosAsync(IReadOnlyCollection<Guid> pedidos, CancellationToken ct) =>
            registro.CancelarNaoIniciadosAsync(pedidos, ct);
    }
}
