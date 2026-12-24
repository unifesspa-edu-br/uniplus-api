namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CadastrosDaBanca;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Enquanto a pessoa convocada pode mudar o que enviou, a banca que decide não abre o cadastro nem os arquivos dele.</summary>
public sealed class AberturaDuranteOEnvioTests
{
    private static readonly PermissaoSelecao[] DeQuemAvalia = [PermissaoSelecao.AvaliacoesAvaliar, PermissaoSelecao.AvaliacoesConsultar];
    private static readonly PermissaoSelecao[] DeQuemConduz = [.. DeQuemAvalia, PermissaoSelecao.AvaliacoesConduzir];

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Handle_BancaQueDecide_RecusaOCadastroEOArquivoComODia(bool conduz)
    {
        CenarioDaConsultaDosCadastros cenario = new(conduz ? DeQuemConduz : DeQuemAvalia);
        CadastroRecebido cadastro = cenario.Receber(cenario.Publicar(), cenario.Designacao);
        cenario.ReabrirOEnvio(cadastro);

        DomainError esperada = AvaliacaoDaConvocacaoErrors.EnvioEmAndamento(new DateOnly(2027, 2, 6));
        (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Error.Should().Be(esperada);
        (await cenario.AbrirArquivoAsync(cadastro.Avaliacao.Id, Guid.CreateVersion7())).Error.Should().Be(esperada);
        (await cenario.RevelarCpfAsync(cadastro.Avaliacao.Id)).Error.Should().Be(esperada);
        await cenario.Armazenamento.DidNotReceiveWithAnyArgs().GerarUrlLeituraAsync(default!, default!, default, default);
        await cenario.Processo.Respostas.DidNotReceiveWithAnyArgs().LerDosEnviosAsync(default!, default!, default);
    }

    [Fact]
    public async Task Handle_QuemNaoPodeAbrirOCadastro_ContinuaSemEncontraLo()
    {
        CenarioDaConsultaDosCadastros cenario = new(DeQuemAvalia);
        CadastroRecebido cadastro = cenario.Receber(cenario.Publicar());
        cenario.ReabrirOEnvio(cadastro);

        (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Error.Should().Be(AvaliacaoDaConvocacaoErrors.NaoEncontrada());
        (await cenario.AbrirArquivoAsync(cadastro.Avaliacao.Id, Guid.CreateVersion7())).Error.Should().Be(AvaliacaoDaConvocacaoErrors.NaoEncontrada());
    }
}
