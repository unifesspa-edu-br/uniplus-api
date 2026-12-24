namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CadastrosDaBanca;

using System.Text.Json;

using AwesomeAssertions;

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
    public async Task Handle_InscricaoCanceladaDepoisDoParecer_AvisaSoNaDevolucao()
    {
        CenarioDaConsultaDosCadastros cenario = new(DeQuemConduz);
        CadastroRecebido cadastro = Receber(cenario);
        Registrar(cenario, cadastro.Avaliacao);
        cenario.SituacaoDaInscricao = SituacaoInscricao.Cancelada;

        CadastroAbertoDto aberto = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!;

        aberto.ImpedimentosDaDevolucao.Should().ContainSingle().Which.Codigo.Should().Be(InscricaoErrorCodes.InscricaoCancelada);
        aberto.ImpedimentosDoParecer.Should().NotContain(static impedimento => impedimento.Codigo == InscricaoErrorCodes.InscricaoCancelada);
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
