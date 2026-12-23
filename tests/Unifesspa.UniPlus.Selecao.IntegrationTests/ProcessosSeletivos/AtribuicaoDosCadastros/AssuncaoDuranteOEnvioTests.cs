namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ApoioDoBloqueioDaBanca;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros.AssuncaoNaTransacaoDeTeste;

/// <summary>
/// O envio da pessoa convocada e a assunção do cadastro dela ao mesmo tempo, cada um na sua transação. Os dois só leem o processo com bloqueio
/// compartilhado: nenhum espera o outro, e a assunção só conta o envio já confirmado.
/// </summary>
public sealed class AssuncaoDuranteOEnvioTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    private static readonly PessoaDaBanca Avaliadora = new("emissor", "avaliadora");
    private static readonly DateTimeOffset NovoEnvio = new(2027, 2, 2, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Assumir_EnvioAindaNaoConfirmado_RecusaSemEsperarEAceitaDepoisDaConfirmacao()
    {
        await using CenarioDeCadastrosDaBanca cenario = await CenarioDeCadastrosDaBanca.CriarNaPreAnaliseAsync(fixture.CreateDbContext);
        DesignacaoNaBanca designacao = await cenario.DesignarAsync(Avaliadora);
        ConvocadoDaPreAnaliseDeTeste convocado = await ConvocadoDaPreAnaliseDeTeste.ConvocarAsync(cenario);
        await using TransacaoQueRetemBloqueios envio = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        await TravarOProcessoAsync(envio, cenario);
        await convocado.EnviarAsync(envio.Contexto);

        Result<CadastroAssumidoDto> antes = await AssumirEConfirmarAsync(cenario, convocado);
        await envio.ConfirmarAsync();
        Result<CadastroAssumidoDto> depois = await AssumirEConfirmarAsync(cenario, convocado);

        antes.Errors.Select(recusa => recusa.Error.Code).Should().Equal(AvaliacaoDaConvocacaoErrorCodes.SemEnvio);
        depois.IsSuccess.Should().BeTrue();
        (await cenario.AtribuicoesAsync(convocado.Cadastro)).Should().ContainSingle().Which.DesignacaoId.Should().Be(designacao.Id);
    }

    [Fact]
    public async Task Reenviar_ComAAssuncaoAindaAberta_NaoEsperaEOsDoisFicamGravados()
    {
        await using CenarioDeCadastrosDaBanca cenario = await CenarioDeCadastrosDaBanca.CriarNaPreAnaliseAsync(fixture.CreateDbContext);
        DesignacaoNaBanca designacao = await cenario.DesignarAsync(Avaliadora);
        ConvocadoDaPreAnaliseDeTeste convocado = await ConvocadoDaPreAnaliseDeTeste.ConvocarAsync(cenario);
        Guid preenchimento = await convocado.EnviarAsync(cenario.Designacoes.Contexto);
        await using TransacaoQueRetemBloqueios assuncao = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);

        (await AssumirAsync(assuncao, cenario, Avaliadora, convocado.Cadastro)).IsSuccess.Should().BeTrue();
        await ReenviarAsync(cenario, preenchimento).WaitAsync(EsperaMaxima);
        await assuncao.ConfirmarAsync();

        (await cenario.CadastroAsync(convocado.Cadastro)).DesignacaoId.Should().Be(designacao.Id);
        (await cenario.Designacoes.Contexto.Set<PreenchimentoDoFormularioRecord>().AsNoTracking().SingleAsync(p => p.Id == preenchimento))
            .EnviadoEm.Should().Be(NovoEnvio);
    }

    private async Task<Result<CadastroAssumidoDto>> AssumirEConfirmarAsync(CenarioDeCadastrosDaBanca cenario, ConvocadoDaPreAnaliseDeTeste convocado)
    {
        await using TransacaoQueRetemBloqueios assuncao = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        Result<CadastroAssumidoDto> resultado = await AssumirAsync(assuncao, cenario, Avaliadora, convocado.Cadastro).WaitAsync(EsperaMaxima);
        await assuncao.ConfirmarAsync();
        return resultado;
    }

    private async Task ReenviarAsync(CenarioDeCadastrosDaBanca cenario, Guid preenchimento)
    {
        await using TransacaoQueRetemBloqueios envio = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        await TravarOProcessoAsync(envio, cenario);
        await envio.Contexto.Set<PreenchimentoDoFormularioRecord>().Where(p => p.Id == preenchimento)
            .ExecuteUpdateAsync(alteracao => alteracao.SetProperty(p => p.EnviadoEm, NovoEnvio));
        await envio.ConfirmarAsync();
    }

    // O envio toma o mesmo bloqueio compartilhado do processo antes de gravar.
    private static Task TravarOProcessoAsync(TransacaoQueRetemBloqueios envio, CenarioDeCadastrosDaBanca cenario) =>
        ProcessoSeletivoRepositoryDeTeste.Criar(envio.Contexto, Espera).TravarParaLeituraAsync(cenario.ProcessoId, CancellationToken.None);
}
