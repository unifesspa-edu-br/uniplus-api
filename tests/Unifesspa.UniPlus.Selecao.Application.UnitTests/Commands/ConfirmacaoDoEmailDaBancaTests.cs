namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services.ConfirmacaoDoEmail;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

public sealed class ConfirmacaoDoEmailDaBancaTests
{
    private readonly CenarioDaConfirmacaoDoEmail _cenario = new();

    [Fact(DisplayName = "O pedido de código grava o resumo dele e devolve um e-mail de prazo curto ao endereço informado")]
    public async Task Pedir_EnviaOCodigoAoEndereco()
    {
        Result<IReadOnlyList<object>> enviado = await _cenario.PedirAsync("  Fernanda.Drumond@GMAIL.com ");

        EnviarEmail email = enviado.Value!.Should().ContainSingle().Which.Should().BeOfType<EnviarEmail>().Subject;
        email.Destinatario.Should().Be(CenarioDaConfirmacaoDoEmail.Endereco);
        email.Finalidade.Should().Be("selecao.codigo-de-confirmacao-do-email");
        email.MensagemId.Should().Be(_cenario.Pedidos.Single().PedidoDeEmailId);
        email.CorpoTexto.Should().Contain("Ele vale até 09:15 de 03/02/2026 (horário de Belém).").And.NotContain("Fernanda");
    }

    [Theory(DisplayName = "O endereço que não é do Gmail é recusado e nada é gravado")]
    [InlineData("fernanda@unifesspa.edu.br")]
    [InlineData("sem arroba")]
    [InlineData(null)]
    public async Task Pedir_EnderecoForaDoGmail_Recusa(string? endereco)
    {
        Result<IReadOnlyList<object>> enviado = await _cenario.PedirAsync(endereco);

        Codigos(enviado).Should().Equal(InscricaoErrorCodes.EnderecoForaDoGmail);
        _cenario.Pedidos.Should().BeEmpty();
    }

    [Fact(DisplayName = "O formulário sem o campo do endereço não aceita pedido de código")]
    public async Task Pedir_SemOCampo_Recusa()
    {
        CenarioDaConfirmacaoDoEmail cenario = new(comOCampo: false);

        Codigos(await cenario.PedirAsync()).Should().Equal(ConfirmacaoDoEmailErrorCodes.CampoNaoPedido);
        (await cenario.LerAsync()).Should().BeNull();
    }

    [Fact(DisplayName = "Depois do prazo de envio o pedido de código é recusado")]
    public async Task Pedir_ForaDoPrazo_Recusa()
    {
        _cenario.Agora = CenarioDoRascunhoDaConvocacao.Fim.AddMinutes(1);

        Codigos(await _cenario.PedirAsync()).Should().NotBeEmpty();
        _cenario.Pedidos.Should().BeEmpty();
    }

    [Fact(DisplayName = "Com a confirmação indisponível o pedido é recusado sem gravar")]
    public async Task Pedir_Indisponivel_Recusa()
    {
        _cenario.Opcoes.PedidoDeConfirmacao = "INDISPONIVEL";

        Codigos(await _cenario.PedirAsync()).Should().Equal(ConfirmacaoDoEmailErrorCodes.Indisponivel);
        _cenario.Pedidos.Should().BeEmpty();
    }

    [Fact(DisplayName = "O endereço já confirmado não recebe outro código, mesmo com a confirmação indisponível")]
    public async Task Pedir_JaConfirmado_NaoEnvia()
    {
        await _cenario.ConfirmarAsync(await _cenario.ReceberCodigoAsync());
        _cenario.Opcoes.PedidoDeConfirmacao = "INDISPONIVEL";

        Result<IReadOnlyList<object>> enviado = await _cenario.PedirAsync();

        enviado.Value.Should().BeEmpty();
        _cenario.Pedidos.Should().ContainSingle();
    }

    [Fact(DisplayName = "Antes do intervalo o novo pedido é recusado com o tempo que falta")]
    public async Task Pedir_AntesDoIntervalo_Recusa()
    {
        await _cenario.PedirAsync();
        _cenario.Agora = _cenario.Agora.AddSeconds(30);

        Result<IReadOnlyList<object>> recusa = await _cenario.PedirAsync();

        FieldError unica = recusa.Errors.Should().ContainSingle().Which;
        unica.Error.Code.Should().Be(ConfirmacaoDoEmailErrorCodes.AguardeParaNovoCodigo);
        unica.TempoRestante.Should().Be(TimeSpan.FromSeconds(90));
    }

    [Fact(DisplayName = "Pedidos para endereços diferentes contam no mesmo limite de 24 horas da convocação")]
    public async Task Pedir_EnderecosDiferentesAcimaDoLimite_Recusa()
    {
        _cenario.Opcoes.LimiteEm24Horas = 2;
        (await _cenario.PedirAsync("primeiro@gmail.com")).IsSuccess.Should().BeTrue();
        _cenario.Agora = _cenario.Agora.Add(_cenario.Opcoes.Intervalo);
        (await _cenario.PedirAsync("segundo@gmail.com")).IsSuccess.Should().BeTrue();
        _cenario.Agora = _cenario.Agora.Add(_cenario.Opcoes.Intervalo);

        Result<IReadOnlyList<object>> recusa = await _cenario.PedirAsync("terceiro@gmail.com");

        FieldError unica = recusa.Errors.Should().ContainSingle().Which;
        unica.Error.Code.Should().Be(ConfirmacaoDoEmailErrorCodes.AguardeParaNovoCodigo);
        unica.TempoRestante.Should().Be(TimeSpan.FromHours(24) - _cenario.Opcoes.Intervalo * 2);
        _cenario.Pedidos.Should().HaveCount(2);
    }

    [Fact(DisplayName = "O novo pedido cancela o e-mail anterior que ainda não saiu e apaga o resumo do código anterior")]
    public async Task Pedir_DeNovo_CancelaOAnterior()
    {
        await _cenario.PedirAsync();
        Guid anterior = _cenario.Pedidos.Single().PedidoDeEmailId;
        _cenario.Agora = _cenario.Agora.AddMinutes(2);

        await _cenario.PedirAsync();

        await _cenario.PedidosDeEmail.Received(1).CancelarNaoIniciadosAsync(
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == anterior), Arg.Any<CancellationToken>());
        _cenario.Pedidos.Select(static pedido => pedido.Numero).Should().Equal(1, 2);
        _cenario.Pedidos.Select(static pedido => pedido.CodigoResumo is null).Should().Equal(true, false);
    }

    [Fact(DisplayName = "O código certo confirma o endereço salvo no formulário")]
    public async Task Confirmar_CodigoCerto_Confirma()
    {
        _cenario.Salvar(CenarioDaConfirmacaoDoEmail.Endereco);
        string codigo = await _cenario.ReceberCodigoAsync();
        (await _cenario.LerAsync())!.Situacao.Codigo.Should().Be("AGUARDANDO_CONFIRMACAO");

        Result<ResultadoDaConfirmacaoDoEmail> conferido = await _cenario.ConfirmarAsync($" {codigo} ");

        conferido.IsSuccess.Should().BeTrue();
        ConfirmacaoDoEmailDto lido = (await _cenario.LerAsync())!;
        lido.Situacao.Codigo.Should().Be("CONFIRMADO");
        lido.UltimoPedido!.Confirmado.Should().BeTrue();
    }

    [Fact(DisplayName = "Cada código errado gasta uma tentativa, e o texto sem a forma do código não gasta")]
    public async Task Confirmar_CodigoErrado_ContaATentativa()
    {
        string codigo = await _cenario.ReceberCodigoAsync();
        string errado = codigo == "00000000" ? "11111111" : "00000000";

        Codigos(await _cenario.ConfirmarAsync(errado)).Should().Equal(ConfirmacaoDoEmailErrorCodes.CodigoIncorreto);
        Codigos(await _cenario.ConfirmarAsync("1234")).Should().Equal(ConfirmacaoDoEmailErrorCodes.CodigoIncorreto);

        _cenario.Pedidos.Single().TentativasRestantes.Should().Be(4);
        await _cenario.Convocacao.UnidadeDeTrabalho.Received(2).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O texto sem a forma do código, com o pedido vencido, recebe o aviso de vencimento")]
    public async Task Confirmar_TextoSemFormaDeCodigoVencido_AvisaOVencimento()
    {
        await _cenario.ReceberCodigoAsync();
        _cenario.Agora = _cenario.Agora.AddHours(1);

        Codigos(await _cenario.ConfirmarAsync("1234")).Should().Equal(ConfirmacaoDoEmailErrorCodes.CodigoVencido);

        _cenario.Pedidos.Single().TentativasRestantes.Should().Be(5);
        (await _cenario.LerAsync())!.UltimoPedido!.SegundosParaVencer.Should().Be(0);
    }

    [Fact(DisplayName = "Fora do prazo de envio o código digitado não é conferido nem gasta tentativa")]
    public async Task Confirmar_ForaDoPrazo_NaoGastaTentativa()
    {
        string codigo = await _cenario.ReceberCodigoAsync();
        _cenario.Agora = CenarioDoRascunhoDaConvocacao.Fim.AddMinutes(1);

        Codigos(await _cenario.ConfirmarAsync(codigo)).Should().NotBeEmpty();

        _cenario.Pedidos.Single().TentativasRestantes.Should().Be(5);
    }

    [Fact(DisplayName = "O código já enviado é aceito depois que a confirmação fica indisponível")]
    public async Task Confirmar_Indisponivel_AceitaOCodigoEmitido()
    {
        string codigo = await _cenario.ReceberCodigoAsync();
        _cenario.Opcoes.PedidoDeConfirmacao = "INDISPONIVEL";

        (await _cenario.ConfirmarAsync(codigo)).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "Sem código pedido a digitação é recusada")]
    public async Task Confirmar_SemPedido_Recusa() =>
        Codigos(await _cenario.ConfirmarAsync("12345678")).Should().Equal(ConfirmacaoDoEmailErrorCodes.CodigoVencido);

    [Fact(DisplayName = "Ao abrir, o campo vem não informado, com o fim do prazo de envio e a opção do ambiente")]
    public async Task Abrir_ComOCampo_MostraASituacao()
    {
        Result<FormularioDaConvocacaoDto> aberto = await _cenario.Convocacao.AbrirAsync();

        ConfirmacaoDoEmailDto confirmacao = aberto.Value!.ConfirmacaoDoEmail!;
        confirmacao.Situacao.Codigo.Should().Be("NAO_INFORMADO");
        confirmacao.PedidoDeConfirmacao.Codigo.Should().Be("INDISPONIVEL");
        confirmacao.AlteravelAte.Should().Be(CenarioDoRascunhoDaConvocacao.Fim);
        confirmacao.UltimoPedido.Should().BeNull();
    }

    private static IEnumerable<string> Codigos<T>(Result<T> resultado) => resultado.Errors.Select(static erro => erro.Error.Code);

    private static IEnumerable<string> Codigos(Result resultado) => resultado.Errors.Select(static erro => erro.Error.Code);
}
