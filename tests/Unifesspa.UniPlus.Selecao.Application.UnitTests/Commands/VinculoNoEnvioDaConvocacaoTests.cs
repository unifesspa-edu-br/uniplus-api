namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class VinculoNoEnvioDaConvocacaoTests
{
    private readonly CenarioDoEnvioDoFormulario _cenario = new(CenarioDaVerificacaoDoVinculo.VersaoComDocumentoQueDependeDoVinculo());

    [Fact(DisplayName = "Sem a verificação do vínculo o envio é recusado, e nada se grava")]
    public async Task Enviar_VinculoNaoVerificado_Recusa()
    {
        Guardada(null);

        (await CodigosAsync()).Should().Equal(PreenchimentoDaConvocacaoErrorCodes.VinculoNaoVerificado);
        await _cenario.Convocacao.Preenchimentos.DidNotReceiveWithAnyArgs().GravarEnvioAsync(default!, default);
    }

    [Fact(DisplayName = "Quem não tem vínculo envia sem o documento")]
    public async Task Enviar_SemVinculo_Aceita()
    {
        Guardada(false);

        (await CodigosAsync()).Should().BeEmpty();
    }

    [Fact(DisplayName = "O comprovante leva a resposta que o envio leu, numa leitura só")]
    public async Task Enviar_ComResposta_ComprovanteLevaALida()
    {
        Guardada(false);

        await _cenario.EnviarAsync();

        await _cenario.Comprovantes.Received(1).AdicionarComprovanteAsync(
            Arg.Is<ComprovanteInscricao>(static c => c.Vinculo == new VinculoVerificado(false, CenarioDoRascunhoDaConvocacao.Inicio)), Arg.Any<CancellationToken>());
        await _cenario.Convocacao.Vinculos.ReceivedWithAnyArgs(1).ObterAsync(default!, default!, default);
    }

    [Fact(DisplayName = "De quem tem vínculo o documento é exigido, e o envio sem ele é recusado como documento ausente")]
    public async Task Enviar_ComVinculo_ExigeODocumento()
    {
        Guardada(true);

        (await CodigosAsync()).Should().Equal(InscricaoErrorCodes.DocumentoObrigatorioAusente);
    }

    [Fact(DisplayName = "O formulário que não depende do vínculo não lê a verificação guardada")]
    public async Task Obter_FormularioQueNaoDepende_NaoLe()
    {
        CenarioDoRascunhoDaConvocacao semVinculo = new();

        FormularioDeUmaConvocacao aberto = await AbrirAsync(semVinculo);

        aberto.Vinculo.Situacao.Should().Be(SituacaoDoVinculoAtivo.NaoSeAplica);
        await semVinculo.Vinculos.DidNotReceiveWithAnyArgs().ObterAsync(default!, default!, default);
    }

    [Theory(DisplayName = "Só se pode pedir a verificação enquanto está pendente e o prazo está aberto")]
    [InlineData(null, true, true)]
    [InlineData(null, false, false)]
    [InlineData(true, true, false)]
    [InlineData(false, true, false)]
    public async Task Obter_PodeVerificar(bool? possui, bool prazoAberto, bool esperado)
    {
        Guardada(possui);

        FormularioDeUmaConvocacao aberto = await AbrirAsync(_cenario.Convocacao);

        aberto.Vinculo.ParaResposta(prazoAberto).PodeVerificar.Should().Be(esperado);
    }

    private static async Task<FormularioDeUmaConvocacao> AbrirAsync(CenarioDoRascunhoDaConvocacao convocacao) =>
        (await convocacao.Acesso().ObterFormularioAsync(convocacao.ProcessoId,
            new(convocacao.ConvocacaoId, CenarioDoRascunhoDaConvocacao.Formulario), convocacao.Usuario, CancellationToken.None)).Value!;

    private async Task<IReadOnlyList<string>> CodigosAsync()
    {
        Result<EnvioRegistrado> enviado = await _cenario.EnviarAsync();
        return [.. enviado.Errors.Select(static e => e.Error.Code)];
    }

    private void Guardada(bool? possui)
    {
        Dictionary<Guid, VinculoVerificado> guardado = [];
        if (possui is { } resposta)
        {
            guardado[_cenario.Convocacao.InscricaoId] = new VinculoVerificado(resposta, CenarioDoRascunhoDaConvocacao.Inicio);
        }

        _cenario.Convocacao.Vinculos.ObterAsync(Arg.Any<ChamadaDaVerificacao>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(guardado);
    }
}
