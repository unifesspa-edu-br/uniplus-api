namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class EnvioComEmailNaoConfirmadoTests
{
    private const string Endereco = "fernanda.drumond@gmail.com";

    [Fact(DisplayName = "Com a confirmação obrigatória, o envio sem o endereço confirmado é recusado no campo e nada é gravado")]
    public async Task Obrigatorio_SemConfirmacao_Recusa()
    {
        CenarioDoEnvioDoFormulario cenario = Cenario("OBRIGATORIO", Endereco);

        Result<EnvioRegistrado> enviado = await cenario.EnviarAsync();

        FieldError recusa = enviado.Errors.Should().ContainSingle().Which;
        recusa.Field.Should().Be(EnderecoDoGmail.CodigoDoDado);
        recusa.Error.Code.Should().Be(PreenchimentoDaConvocacaoErrorCodes.EmailNaoConfirmado);
        await cenario.Convocacao.Preenchimentos.DidNotReceiveWithAnyArgs().GravarEnvioAsync(default!, default);
    }

    [Fact(DisplayName = "Com o endereço confirmado nesta convocação, o envio é aceito")]
    public async Task Obrigatorio_Confirmado_Envia()
    {
        CenarioDoEnvioDoFormulario cenario = Cenario("OBRIGATORIO", Endereco);
        Confirmar(cenario, " Fernanda.Drumond@gmail.com ");

        (await cenario.EnviarAsync()).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "O endereço trocado depois da confirmação volta a ser recusado")]
    public async Task Obrigatorio_EnderecoTrocado_Recusa()
    {
        CenarioDoEnvioDoFormulario cenario = Cenario("OBRIGATORIO", "outra.pessoa@gmail.com");
        Confirmar(cenario, Endereco);

        Codigos(await cenario.EnviarAsync()).Should().Equal(PreenchimentoDaConvocacaoErrorCodes.EmailNaoConfirmado);
    }

    [Theory(DisplayName = "A correção do formulário enviado só é aceita com o endereço que vai nela já confirmado")]
    [InlineData(Endereco, null, true)]
    [InlineData(Endereco, "outra.pessoa@gmail.com", false)]
    [InlineData(null, null, false)]
    public async Task Obrigatorio_Correcao(string? confirmado, string? enderecoNovo, bool aceita)
    {
        CenarioDoEnvioDoFormulario cenario = Cenario("OBRIGATORIO", Endereco);
        JaEnviou(cenario);
        cenario.Convocacao.Recebido = new(Respostas("Marisqueira", enderecoNovo));
        if (confirmado is not null)
        {
            Confirmar(cenario, confirmado);
        }

        Result<EnvioRegistrado> corrigido = await cenario.EnviarAsync();

        corrigido.IsSuccess.Should().Be(aceita);
        await cenario.Convocacao.Preenchimentos.Received(aceita ? 1 : 0)
            .GravarEnvioAsync(Arg.Any<PreenchimentoDaConvocacao>(), Arg.Any<CancellationToken>());
    }

    [Theory(DisplayName = "O endereço vazio ou fora do Gmail não recebe também a recusa da confirmação")]
    [InlineData("")]
    [InlineData("fernanda@unifesspa.edu.br")]
    public async Task Obrigatorio_EnderecoInvalido_SoARecusaDoCampo(string endereco)
    {
        CenarioDoEnvioDoFormulario cenario = Cenario("OBRIGATORIO", endereco);

        Codigos(await cenario.EnviarAsync()).Should().NotContain(PreenchimentoDaConvocacaoErrorCodes.EmailNaoConfirmado);
    }

    [Theory(DisplayName = "Sem a obrigação, o envio não consulta os códigos pedidos")]
    [InlineData("OPCIONAL")]
    [InlineData("INDISPONIVEL")]
    public async Task SemObrigacao_NaoConfere(string pedido)
    {
        CenarioDoEnvioDoFormulario cenario = Cenario(pedido, Endereco);

        (await cenario.EnviarAsync()).IsSuccess.Should().BeTrue();
        await cenario.Confirmacoes.DidNotReceiveWithAnyArgs().ListarDaConvocacaoAsync(default, default);
    }

    private static CenarioDoEnvioDoFormulario Cenario(string pedidoDeConfirmacao, string endereco)
    {
        CenarioDoEnvioDoFormulario cenario = new(FormularioDaInscricaoDeTeste.EnvelopeCom(new FormularioDaInscricaoDeTeste(
            CenarioDoRascunhoDaConvocacao.Formulario, Obrigatorio: true,
            [CenarioDoRascunhoDaConvocacao.Dado, EnderecoDoGmail.CodigoDoDado], [])));
        cenario.OpcoesDaConfirmacao.PedidoDeConfirmacao = pedidoDeConfirmacao;
        cenario.Convocacao.Recebido = new(Respostas("Pescadora", endereco));

        return cenario;
    }

    private static Dictionary<string, JsonElement> Respostas(string dado, string? endereco)
    {
        Dictionary<string, JsonElement> respostas = CenarioDoRascunhoDaConvocacao.Resposta(CenarioDoRascunhoDaConvocacao.Dado, dado);
        if (endereco is not null)
        {
            respostas[EnderecoDoGmail.CodigoDoDado] = JsonSerializer.SerializeToElement(endereco);
        }

        return respostas;
    }

    // O formulário já saiu por esta convocação, com o endereço nas respostas guardadas.
    private static void JaEnviou(CenarioDoEnvioDoFormulario cenario)
    {
        cenario.Convocacao.JaEnviado = true;
        cenario.Convocacao.EnviadoNesta = true;
        cenario.Convocacao.Preenchimentos.ObterConteudoAsync(
                Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null), Respostas("Pescadora", Endereco),
                new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), []));
    }

    private static void Confirmar(CenarioDoEnvioDoFormulario cenario, string endereco)
    {
        byte[] resumo = [1, 2, 3];
        ConfirmacaoDoEmailDaBanca pedido = ConfirmacaoDoEmailDaBanca.Pedir(
            Guid.CreateVersion7(),
            new(cenario.Convocacao.InscricaoId, cenario.Convocacao.ConvocacaoId, 1, endereco, Guid.CreateVersion7()),
            resumo,
            new(cenario.Convocacao.Agora, TimeSpan.FromMinutes(15), 5));
        pedido.Conferir(resumo, cenario.Convocacao.Agora);
        cenario.Confirmacoes.ListarDaConvocacaoAsync(cenario.Convocacao.ConvocacaoId, Arg.Any<CancellationToken>()).Returns([pedido]);
    }

    private static IEnumerable<string> Codigos(Result<EnvioRegistrado> resultado) => resultado.Errors.Select(static erro => erro.Error.Code);
}
