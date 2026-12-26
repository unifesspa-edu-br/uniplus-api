namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CadastrosDaBanca;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using static ParecerVigenteNoCadastroAbertoTests;

public sealed class ImpedimentosDaDevolucaoNoCadastroAbertoTests
{
    private static readonly PermissaoSelecao[] DeQuemAvalia = [PermissaoSelecao.AvaliacoesAvaliar, PermissaoSelecao.AvaliacoesConsultar];
    private static readonly PermissaoSelecao[] DeQuemConduz = [.. DeQuemAvalia, PermissaoSelecao.AvaliacoesConduzir];

    [Fact]
    public async Task Handle_CadastroComParecer_QuemConduzPodeDevolver()
    {
        CenarioDaConsultaDosCadastros cenario = new(DeQuemConduz);
        CadastroRecebido cadastro = Receber(cenario);
        Registrar(cenario, cadastro.Avaliacao);

        JsonElement aberto = await AbrirEmJsonAsync(cenario, cadastro);

        aberto.GetProperty("podeDevolver").GetBoolean().Should().BeTrue();
        aberto.GetProperty("impedimentosDaDevolucao").GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task Handle_TodasAsRecusasDaSituacao_VemJuntasNaOrdemDaDevolucao()
    {
        CenarioDaConsultaDosCadastros cenario = new(DeQuemConduz);
        CadastroRecebido cadastro = Receber(cenario);
        cenario.PublicarResultado(cadastro);
        cenario.Processo.Publicar([cenario.Etapa], [.. cenario.Exigencias]);
        cenario.SituacaoDaInscricao = SituacaoInscricao.Cancelada;

        CadastroAbertoDto aberto = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!;

        aberto.PodeDevolver.Should().BeFalse();
        aberto.ImpedimentosDaDevolucao!.Select(static impedimento => impedimento.Codigo).Should().Equal(
            AtoDaBancaErrorCodes.ConfiguracaoMudou,
            AvaliacaoDaConvocacaoErrorCodes.ResultadoPublicado,
            AvaliacaoDaConvocacaoErrorCodes.NaoConcluida,
            InscricaoErrorCodes.InscricaoCancelada);
    }

    [Fact]
    public async Task Handle_InscricaoCanceladaDepoisDoParecer_AvisaNaDevolucaoENoParecer()
    {
        CenarioDaConsultaDosCadastros cenario = new(DeQuemConduz);
        CadastroRecebido cadastro = Receber(cenario);
        Registrar(cenario, cadastro.Avaliacao);
        cenario.SituacaoDaInscricao = SituacaoInscricao.Cancelada;

        CadastroAbertoDto aberto = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!;

        aberto.ImpedimentosDaDevolucao.Should().ContainSingle().Which.Codigo.Should().Be(InscricaoErrorCodes.InscricaoCancelada);
        aberto.ImpedimentosDoParecer.Should().ContainSingle(static impedimento => impedimento.Codigo == InscricaoErrorCodes.InscricaoCancelada);
    }

    [Theory(DisplayName = "Na banca encerrada, o que impede devolver é só o encerramento, com o código e a mensagem da devolução")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_BancaEncerrada_ImpedeDevolverSoPeloEncerramento(bool poderiaDevolver)
    {
        CenarioDaConsultaDosCadastros cenario = new(DeQuemConduz);
        CadastroRecebido cadastro = Receber(cenario);
        if (poderiaDevolver)
        {
            Registrar(cenario, cadastro.Avaliacao);
        }

        cenario.EncerrarABanca();

        CadastroAbertoDto aberto = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!;

        DomainError encerrada = CadastroDaBancaErrors.BancaEncerrada();
        aberto.PodeDevolver.Should().BeFalse();
        aberto.ImpedimentosDaDevolucao.Should().Equal(new ImpedimentoDoAtoDto(encerrada.Code, encerrada.Message));
    }

    [Fact(DisplayName = "Quem só avalia não devolve, e o encerramento da banca não é lido")]
    public async Task Handle_QuemSoAvaliaEmBancaEncerrada_NaoLeOEncerramento()
    {
        CenarioDaConsultaDosCadastros cenario = new(DeQuemAvalia);
        cenario.EncerrarABanca();
        cenario.Cadastramento.ClearReceivedCalls();

        CadastroAbertoDto aberto = (await cenario.AbrirAsync(Receber(cenario).Avaliacao.Id)).Value!;

        aberto.ImpedimentosDaDevolucao.Should().BeNull();
        cenario.Cadastramento.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "Listar os cadastros da banca não lê o encerramento dela")]
    public async Task Listar_VariosCadastros_NaoLeOEncerramento()
    {
        CenarioDaConsultaDosCadastros cenario = new(DeQuemConduz);
        cenario.Listar(Receber(cenario), Receber(cenario));

        (await cenario.ListarAsync()).IsSuccess.Should().BeTrue();

        cenario.Cadastramento.ReceivedCalls().Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_QuemSoAvalia_NaoRecebeOsCamposDaDevolucao()
    {
        CenarioDaConsultaDosCadastros cenario = new(DeQuemAvalia);
        CadastroRecebido cadastro = Receber(cenario);
        Registrar(cenario, cadastro.Avaliacao);

        JsonElement aberto = await AbrirEmJsonAsync(cenario, cadastro);

        aberto.EnumerateObject().Select(static campo => campo.Name).Should().NotContain(["podeDevolver", "impedimentosDaDevolucao"]);
    }

    private static async Task<JsonElement> AbrirEmJsonAsync(CenarioDaConsultaDosCadastros cenario, CadastroRecebido cadastro) =>
        JsonSerializer.SerializeToElement((await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!, JsonSerializerOptions.Web);
}
