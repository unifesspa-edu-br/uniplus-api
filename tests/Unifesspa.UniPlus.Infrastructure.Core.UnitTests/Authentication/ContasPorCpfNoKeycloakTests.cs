namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Authentication;

using System.Net;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Infrastructure.Core.Authentication;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

using static Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Authentication.ManipuladorDeRespostasSimulado;

public sealed class ContasPorCpfNoKeycloakTests : IDisposable
{
    private static readonly Cpf CpfConsultado = CpfDeTeste.Gerar("481926350");

    private readonly CenarioDaConsultaDeConta _cenario = CenarioDaConsultaDeConta.Criar();

    public void Dispose() => _cenario.Dispose();

    [Fact(DisplayName = "Resposta 200 com um objeto é a conta, com o emissor aceito, o identificador e o nome")]
    public async Task ObterAsync_ObjetoUnico_DevolveAConta()
    {
        _cenario.Rede.DaConsulta = _ => Resposta(HttpStatusCode.OK, """{ "contaId": "conta-1", "nome": "  Pessoa Exemplo  ", "email": " pessoa@instituicao.test " }""");

        ContaEncontrada? conta = await _cenario.Consulta.ObterAsync(CpfConsultado, CancellationToken.None);

        conta.Should().Be(new ContaEncontrada(CenarioDaConsultaDeConta.Emissor, "conta-1", "Pessoa Exemplo", "pessoa@instituicao.test"));
    }

    [Theory(DisplayName = "A conta sem e-mail, com a chave nula ou em branco, é encontrada sem e-mail")]
    [InlineData("null")]
    [InlineData("\"   \"")]
    public async Task ObterAsync_ContaSemEmail_DevolveEmailNulo(string email)
    {
        _cenario.Rede.DaConsulta = _ => Resposta(HttpStatusCode.OK, $$"""{ "contaId": "conta-1", "nome": "Pessoa Exemplo", "email": {{email}} }""");

        ContaEncontrada? conta = await _cenario.Consulta.ObterAsync(CpfConsultado, CancellationToken.None);

        conta.Should().Be(new ContaEncontrada(CenarioDaConsultaDeConta.Emissor, "conta-1", "Pessoa Exemplo", null));
    }

    [Fact(DisplayName = "Resposta 404 do Keycloak é conta ausente, desativada ou ambígua, sem consultar o emissor")]
    public async Task ObterAsync_Resposta404_DevolveNuloSemConsultarEmissor()
    {
        ContaEncontrada? conta = await _cenario.Consulta.ObterAsync(CpfConsultado, CancellationToken.None);

        conta.Should().BeNull();
        await _cenario.EmissorSimulado.DidNotReceive().ObterAsync(Arg.Any<CancellationToken>());
    }

    [Theory(DisplayName = "Resposta 200 fora do combinado é falha da consulta, não conta ausente")]
    [InlineData("""{ "contaId": " ", "nome": "Pessoa Exemplo", "email": null }""")]
    [InlineData("""{ "contaId": "conta-1", "nome": "", "email": null }""")]
    [InlineData("""{ "nome": "Pessoa Exemplo", "email": null }""")]
    [InlineData("""{ "contaId": "conta-1", "nome": "Pessoa Exemplo" }""")]
    [InlineData("null")]
    [InlineData("{ isto não é JSON")]
    [InlineData("""[{ "contaId": "conta-1", "nome": "Pessoa Exemplo", "email": null }]""")]
    public async Task ObterAsync_RespostaInvalida_LancaFalhaDaConsulta(string corpo)
    {
        _cenario.Rede.DaConsulta = _ => Resposta(HttpStatusCode.OK, corpo);

        await ConferirFalhaSemDadoSensivelAsync();
    }

    [Theory(DisplayName = "Status de erro do Keycloak é falha da consulta sem o corpo da resposta")]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task ObterAsync_StatusDeErro_LancaFalhaDaConsulta(HttpStatusCode status)
    {
        _cenario.Rede.DaConsulta = r => Resposta(status, $"erro com {r.Corpo} e {CenarioDaConsultaDeConta.BaseUrl}");

        await ConferirFalhaSemDadoSensivelAsync();
    }

    [Fact(DisplayName = "Tempo esgotado é falha da consulta")]
    public async Task ObterAsync_TempoEsgotado_LancaFalhaDaConsulta()
    {
        _cenario.Rede.DaConsulta = _ => throw new TaskCanceledException("tempo esgotado", new TimeoutException());

        await ConferirFalhaSemDadoSensivelAsync();
    }

    [Fact(DisplayName = "Falha de rede cuja mensagem cita o endereço e o CPF vira falha sem causa interna")]
    public async Task ObterAsync_FalhaDeRede_NaoLevaAMensagemOriginal()
    {
        _cenario.Rede.DaConsulta = r => throw new HttpRequestException($"falha em {r.Endereco} com {r.Corpo}");

        await ConferirFalhaSemDadoSensivelAsync();
    }

    [Fact(DisplayName = "Emissor indisponível é falha da consulta")]
    public async Task ObterAsync_EmissorIndisponivel_LancaFalhaDaConsulta()
    {
        _cenario.Rede.DaConsulta = _ => Resposta(HttpStatusCode.OK, """{ "contaId": "conta-1", "nome": "Pessoa Exemplo", "email": null }""");
        _cenario.EmissorSimulado.ObterAsync(Arg.Any<CancellationToken>()).Returns<string>(_ => throw new InvalidOperationException("sem configuração"));

        await ConferirFalhaSemDadoSensivelAsync();
    }

    [Fact(DisplayName = "Servidor de identidade sem responder ao obter o emissor continua sendo falha da consulta de conta")]
    public async Task ObterAsync_EmissorSemResposta_LancaFalhaDaConsulta()
    {
        _cenario.Rede.DaConsulta = _ => Resposta(HttpStatusCode.OK, """{ "contaId": "conta-1", "nome": "Pessoa Exemplo", "email": null }""");
        _cenario.EmissorSimulado.ObterAsync(Arg.Any<CancellationToken>()).Returns<string>(_ => throw new EmissorDasContasIndisponivelException());

        await ConferirFalhaSemDadoSensivelAsync();
    }

    [Fact(DisplayName = "Falha ao obter o token é falha da consulta e a consulta não é enviada")]
    public async Task ObterAsync_TokenRecusado_LancaFalhaDaConsultaSemEnviarOCpf()
    {
        _cenario.Rede.DoToken = _ => Resposta(HttpStatusCode.Unauthorized, "{}");

        await ConferirFalhaSemDadoSensivelAsync();

        _cenario.Rede.Consultas.Should().BeEmpty();
    }

    [Fact(DisplayName = "O CPF viaja só no corpo do POST; o endereço e os cabeçalhos não o levam")]
    public async Task ObterAsync_EnviaOCpfSoNoCorpo()
    {
        await _cenario.Consulta.ObterAsync(CpfConsultado, CancellationToken.None);

        RequisicaoRegistrada enviada = _cenario.Rede.Consultas.Should().ContainSingle().Subject;
        enviada.Metodo.Should().Be(HttpMethod.Post);
        enviada.Endereco.AbsoluteUri.Should().Be(CenarioDaConsultaDeConta.BaseUrl + CenarioDaConsultaDeConta.Caminho);
        enviada.Endereco.ToString().Should().NotContain(CpfConsultado.Valor).And.NotContain(CpfConsultado.Formatado);
        enviada.Autorizacao.Should().Be("Bearer token-de-teste");
        enviada.Corpo.Should().Be($$"""{"cpf":"{{CpfConsultado.Valor}}"}""");
    }

    [Fact(DisplayName = "O cancelamento pedido por quem chamou segue como cancelamento")]
    public async Task ObterAsync_CancelamentoDeQuemChamou_Propaga()
    {
        using CancellationTokenSource cancelada = new();
        await cancelada.CancelAsync();

        Func<Task> obter = () => _cenario.Consulta.ObterAsync(CpfConsultado, cancelada.Token);

        await obter.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact(DisplayName = "Token recusado pela consulta é descartado e o próximo pedido obtém outro")]
    public async Task ObterAsync_TokenRecusado401_ObtemOutroNaProximaChamada()
    {
        _cenario.Rede.DaConsulta = _ => Resposta(HttpStatusCode.Unauthorized, "{}");
        await ChamarIgnorandoFalhaAsync();

        _cenario.Rede.DaConsulta = _ => Resposta(HttpStatusCode.NotFound, string.Empty);
        await _cenario.Consulta.ObterAsync(CpfConsultado, CancellationToken.None);

        _cenario.Rede.PedidosDeToken.Should().HaveCount(2);
    }

    [Fact(DisplayName = "Nada do que o cliente escreve no registro de execução leva o CPF, o segredo ou o endereço do Keycloak")]
    public async Task ObterAsync_RegistroDeExecucao_NaoLevaDadoSensivel()
    {
        await _cenario.Consulta.ObterAsync(CpfConsultado, CancellationToken.None);
        _cenario.Rede.DaConsulta = r => Resposta(HttpStatusCode.InternalServerError, r.Corpo);
        await ChamarIgnorandoFalhaAsync();

        _cenario.Registros.Linhas.Should().NotContain(linha => linha.Contains(CpfConsultado.Valor, StringComparison.Ordinal)
            || linha.Contains(CenarioDaConsultaDeConta.Segredo, StringComparison.Ordinal)
            || linha.Contains("identidade.exemplo", StringComparison.Ordinal)
            || linha.StartsWith("System.Net.Http.HttpClient", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "Controle: um cliente HTTP comum escreve a chamada no registro de execução, o que prova a prova anterior")]
    public async Task Controle_ClienteComum_EscreveAChamadaNoRegistro()
    {
        using HttpClient comum = _cenario.ClienteDeControle();

        using HttpResponseMessage resposta = await comum.GetAsync(new Uri("https://identidade.exemplo/qualquer"));

        _cenario.Registros.Linhas.Should().Contain(linha => linha.StartsWith("System.Net.Http.HttpClient.controle", StringComparison.Ordinal));
    }

    private async Task ChamarIgnorandoFalhaAsync()
    {
        Func<Task> obter = () => _cenario.Consulta.ObterAsync(CpfConsultado, CancellationToken.None);
        await obter.Should().ThrowAsync<ContasIndisponiveisException>();
    }

    private async Task ConferirFalhaSemDadoSensivelAsync()
    {
        Func<Task> obter = () => _cenario.Consulta.ObterAsync(CpfConsultado, CancellationToken.None);

        ContasIndisponiveisException falha = (await obter.Should().ThrowAsync<ContasIndisponiveisException>()).Which;

        falha.InnerException.Should().BeNull();
        falha.Message.Should().Be("A consulta de contas não está disponível no momento.");
        string texto = falha.ToString();
        texto.Should().NotContain(CpfConsultado.Valor).And.NotContain("identidade.exemplo").And.NotContain(CenarioDaConsultaDeConta.Segredo);
    }
}
