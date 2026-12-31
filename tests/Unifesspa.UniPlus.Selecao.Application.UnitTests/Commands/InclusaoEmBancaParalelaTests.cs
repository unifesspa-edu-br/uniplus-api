namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

public sealed partial class ConfirmacaoDaComposicaoDaBancaTests
{
    [Fact]
    public async Task LeituraDaDesignacao_BancaSemCadastro_UsaNomeDaAnalise()
    {
        Cenario c = await Cenario.CriarAsync();
        c.ComTitularEmBancaParalela(c.Linhas[1].Pessoa);
        (await c.NomeDaOutraBancaAsync()).Should().Contain("Banca de homologação das inscrições").And.EndWith("banca 2");
    }

    [Theory]
    [InlineData(11, false)]
    [InlineData(12, true)]
    public async Task Incluir_TitularEmOutraBanca_ConfereHorario(int inicioDaOutra, bool aceita)
    {
        Cenario c = await Cenario.CriarAsync();
        c.ComTitularEmBancaParalela(c.Linhas[1].Pessoa);
        DateTimeOffset dia = c.Agora.AddDays(10);
        c.Cadastros.DevolverComNomes((c.Banca, "Banca da manhã", dia.AddHours(8), dia.AddHours(12)),
            (c.OutraBanca, "Banca da tarde", dia.AddHours(inicioDaOutra), dia.AddHours(16)));
        Result<Guid> resultado = await c.Incluir();
        resultado.IsSuccess.Should().Be(aceita);
        if (!aceita)
        {
            ConferirRecusa(resultado, "«Banca da tarde»");
            resultado.Errors.Single().Error.Message.Should().NotContain("Banca da manhã");
        }
    }

    [Fact]
    public async Task Incluir_TitularSemHorarioCadastrado_RecusaComNomeDaBanca()
    {
        Cenario c = await Cenario.CriarAsync();
        c.ComTitularEmBancaParalela(c.Linhas[1].Pessoa);
        ConferirRecusa(await c.Incluir(), "banca 2");
    }

    [Fact]
    public async Task Incluir_SuplenteEmOutraBanca_AceitaSemConsultarAtuacoes()
    {
        Cenario c = await Cenario.CriarAsync();
        c.ComTitularEmBancaParalela(c.Linhas[1].Pessoa);
        (await c.Incluir(TitularidadeNaBanca.Suplente)).IsSuccess.Should().BeTrue();
        await c.Atuacoes.DidNotReceiveWithAnyArgs().ObterTitularesEmOutrasBancasAsync(default, default, default!, default);
    }

    [Fact]
    public async Task Incluir_SemInicioDaVigencia_NaoConsultaAtuacoes()
    {
        Cenario c = await Cenario.CriarAsync();
        (await c.Incluir(semInicio: true)).Errors.Select(erro => erro.Error.Code)
            .Should().Contain(ComposicaoDaBancaErrorCodes.InicioDaVigenciaObrigatorio);
        await c.Atuacoes.DidNotReceiveWithAnyArgs().ObterTitularesEmOutrasBancasAsync(default, default, default!, default);
    }

    [Fact]
    public async Task Incluir_TitularComInscricaoEEmBancaParalela_AcumulaRecusas()
    {
        Cenario c = await Cenario.CriarAsync();
        c.ComTitularEmBancaParalela(c.Linhas[1].Pessoa);
        c.Inscricoes.TemInscricaoEnviadaAsync(default!, default!, default, default).ReturnsForAnyArgs(true);
        (await c.Incluir()).Errors.Select(erro => erro.Error.Code).Should().Equal(
            ComposicaoDaBancaErrorCodes.ImpedidaPorInscricaoNoProcesso, ComposicaoDaBancaErrorCodes.TitularEmBancaParalela);
    }

    private static void ConferirRecusa(Result<Guid> resultado, string nome)
    {
        FieldError erro = resultado.Errors.Should().ContainSingle().Which;
        erro.Field.Should().Be("pessoaDaPortariaId");
        erro.Error.Code.Should().Be(ComposicaoDaBancaErrorCodes.TitularEmBancaParalela);
        erro.Error.Message.Should().Contain(nome);
    }
}
