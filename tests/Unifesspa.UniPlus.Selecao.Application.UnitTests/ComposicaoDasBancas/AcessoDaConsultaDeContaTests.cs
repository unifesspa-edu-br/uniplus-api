namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.ComposicaoDasBancas;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Queries.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

/// <summary>
/// A permissão de designar vale na unidade da fase e alcança qualquer banca dela. Sem permissão, em outra unidade, com
/// fase, etapa ou banca que não se resolve ou com endereço divergente, a resposta é a mesma banca não encontrada, e
/// nada é consultado nem contado.
/// </summary>
public sealed class AcessoDaConsultaDeContaTests
{
    [Fact]
    public async Task Consultar_PermissaoNaUnidadeDaFase_AlcancaQualquerBancaDaUnidade()
    {
        CenarioDaConsultaDeConta c = await CenarioDaConsultaDeConta.CriarAsync();

        (await c.Consultar(c.Consulta(banca: c.Primeira))).IsSuccess.Should().BeTrue();
        (await c.Consultar(c.Consulta(banca: c.Segunda))).IsSuccess.Should().BeTrue();
        c.RecursosAvaliados.Should().OnlyContain(r => r!.UnidadeProprietariaId == c.UnidadeConcedida);
        c.RecursosAvaliados.Select(r => r!.ResourceId).Should().Equal(c.Primeira.Banca, c.Segunda.Banca);
    }

    [Fact]
    public async Task Consultar_PermissaoSoEmOutraUnidade_RecusaComBancaNaoEncontradaESemConsultarNada()
    {
        CenarioDaConsultaDeConta c = await CenarioDaConsultaDeConta.CriarAsync();
        ConsultarContaParaDesignacaoQuery consulta = c.Consulta();
        c.UnidadeConcedida = Guid.NewGuid();

        Result<ContaParaDesignacaoDto> resultado = await c.Consultar(consulta);

        resultado.Error!.Code.Should().Be(ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada);
        await NadaFoiConsultadoNemContadoAsync(c, bancaSolicitada: null);
    }

    [Fact]
    public async Task Consultar_FaseNaoPublicada_RecusaComOMesmoNaoEncontradoEGuardaABancaSolicitada()
    {
        CenarioDaConsultaDeConta c = await CenarioDaConsultaDeConta.CriarAsync();
        ConsultarContaParaDesignacaoQuery consulta = c.Consulta(banca: (Guid.NewGuid(), c.Primeira.Banca));

        Result<ContaParaDesignacaoDto> resultado = await c.Consultar(consulta);

        resultado.Error!.Code.Should().Be(ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada);
        await NadaFoiConsultadoNemContadoAsync(c, bancaSolicitada: consulta.BancaId);
    }

    [Fact]
    public async Task Consultar_BancaQueNaoExiste_RecusaComOMesmoNaoEncontradoEGuardaABancaSolicitada()
    {
        CenarioDaConsultaDeConta c = await CenarioDaConsultaDeConta.CriarAsync();
        ConsultarContaParaDesignacaoQuery consulta = c.Consulta(banca: (c.Primeira.Fase, Guid.NewGuid()));

        Result<ContaParaDesignacaoDto> resultado = await c.Consultar(consulta);

        resultado.Error!.Code.Should().Be(ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada);
        await NadaFoiConsultadoNemContadoAsync(c, bancaSolicitada: consulta.BancaId);
    }

    [Fact]
    public async Task Consultar_EtapaQueAEntradaNaoTem_RecusaComOMesmoNaoEncontrado()
    {
        CenarioDaConsultaDeConta c = await CenarioDaConsultaDeConta.CriarAsync();
        ConsultarContaParaDesignacaoQuery consulta = c.Consulta(etapa: Guid.NewGuid());

        Result<ContaParaDesignacaoDto> resultado = await c.Consultar(consulta);

        resultado.Error!.Code.Should().Be(ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada);
        await NadaFoiConsultadoNemContadoAsync(c, bancaSolicitada: consulta.BancaId);
    }

    [Fact]
    public async Task Consultar_TodasAsRecusasDeLugar_DevolvemAMesmaRespostaSemDiferencaObservavel()
    {
        CenarioDaConsultaDeConta c = await CenarioDaConsultaDeConta.CriarAsync();
        string[] mensagens =
        [
            await MensagemSemABancaAsync(c, c.Consulta(banca: (Guid.NewGuid(), c.Primeira.Banca))),
            await MensagemSemABancaAsync(c, c.Consulta(banca: (c.Primeira.Fase, Guid.NewGuid()))),
            await MensagemSemABancaAsync(c, c.Consulta(etapa: Guid.NewGuid())),
        ];

        mensagens.Distinct(StringComparer.Ordinal).Should().ContainSingle();
    }

    private static async Task<string> MensagemSemABancaAsync(CenarioDaConsultaDeConta c, ConsultarContaParaDesignacaoQuery consulta)
    {
        Result<ContaParaDesignacaoDto> resultado = await c.Consultar(consulta);
        return resultado.Error!.Message.Replace(consulta.BancaId.ToString(), "{banca}", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Consultar_RecusaDeLugarSemResolver_NaoLevaUnidadeNemBancaAoRecursoAvaliado()
    {
        CenarioDaConsultaDeConta c = await CenarioDaConsultaDeConta.CriarAsync();

        await c.Consultar(c.Consulta(banca: (Guid.NewGuid(), Guid.NewGuid())));

        ResourceContext? recurso = c.RecursosAvaliados.Should().ContainSingle().Subject;
        recurso!.UnidadeProprietariaId.Should().BeNull();
        recurso.ResourceId.Should().BeNull();
    }

    [Fact]
    public async Task Consultar_SemSujeitoNaRequisicao_RecusaComIdentidadeIncompletaESemRegistrar()
    {
        CenarioDaConsultaDeConta c = await CenarioDaConsultaDeConta.CriarAsync();
        c.DecisaoForcada = SemSujeito.Instancia;

        Result<ContaParaDesignacaoDto> resultado = await c.Consultar(c.Consulta());

        resultado.IsFailure.Should().BeTrue();
        await c.Registro.DidNotReceiveWithAnyArgs().RegistrarFinalAsync(default!, default, default, default);
        await c.Limite.DidNotReceiveWithAnyArgs().ReservarAsync(default!, default!, default);
        await c.Contas.DidNotReceiveWithAnyArgs().ObterAsync(default!, default);
    }

    [Fact]
    public async Task Consultar_VersaoPublicadaQueNaoSeReidrata_DevolveAFalhaDaLeituraSemVirarBancaNaoEncontradaNemConsumirLimite()
    {
        CenarioDaConsultaDeConta c = await CenarioDaConsultaDeConta.CriarAsync();
        DomainError falha = new(ErrosCodecEnvelope.IntegridadeViolada, "Os bytes congelados não produzem o hash registrado.");
        c.Codecs.Reidratar(default!).ReturnsForAnyArgs(Result<EnvelopeReidratado>.Failure(falha));

        Result<ContaParaDesignacaoDto> resultado = await c.Consultar(c.Consulta());

        resultado.Error.Should().Be(falha);
        resultado.Error!.Code.Should().NotBe(ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada);
        await c.Verificador.DidNotReceiveWithAnyArgs().AvaliarAsync(default!, default, default);
        await c.Registro.DidNotReceiveWithAnyArgs().RegistrarFinalAsync(default!, default, default, default);
        await c.Registro.DidNotReceiveWithAnyArgs().RegistrarInicioAsync(default!, default);
        await c.Limite.DidNotReceiveWithAnyArgs().ReservarAsync(default!, default!, default);
        await c.Contas.DidNotReceiveWithAnyArgs().ObterAsync(default!, default);
        c.LeiturasDoCorpo.Should().Be(0);
    }

    private static async Task NadaFoiConsultadoNemContadoAsync(CenarioDaConsultaDeConta c, Guid? bancaSolicitada)
    {
        await c.Registro.Received(1).RegistrarFinalAsync(
            Arg.Any<RegistroDecisaoAcesso>(), SituacaoDaBuscaDeConta.BuscaNaoExecutada, bancaSolicitada, Arg.Any<CancellationToken>());
        await c.Registro.DidNotReceiveWithAnyArgs().RegistrarInicioAsync(default!, default);
        await c.Limite.DidNotReceiveWithAnyArgs().ReservarAsync(default!, default!, default);
        await c.Contas.DidNotReceiveWithAnyArgs().ObterAsync(default!, default);
    }
}
