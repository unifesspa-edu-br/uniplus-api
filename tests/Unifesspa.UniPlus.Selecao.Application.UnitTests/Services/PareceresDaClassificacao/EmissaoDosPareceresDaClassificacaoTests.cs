namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PareceresDaClassificacao;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static CenarioDoParecerDaClassificacao;

public sealed class EmissaoDosPareceresDaClassificacaoTests
{
    [Fact(DisplayName = "O parecer desfavorável grava o sentido do cálculo, os itens na ordem, o texto cifrado e quem assinou")]
    public async Task EmitirAsync_Desfavoravel_GravaTudo()
    {
        CenarioDoParecerDaClassificacao c = await CriarAsync();

        Result<ReciboDosPareceresDto> resultado = await c.Emissao().EmitirAsync(
            c.Comando([Eliminada], c.MotivoDesfavoravel, [" 9.2 ", "3.8"], Texto), Instante, default);

        resultado.Value.Should().Be(new ReciboDosPareceresDto(1, Instante));
        ParecerDaClassificacao parecer = c.Gravados.Should().ContainSingle().Which;
        (parecer.Sentido, parecer.MotivoId, parecer.CalculoId).Should().Be((SentidoDoMotivo.Desfavoravel, c.MotivoDesfavoravel, c.Calculo.Id));
        parecer.ItensDescumpridos.Select(static item => item.Item).Should().Equal("9.2", "3.8");
        parecer.TextoComplementar!.ParaBytes().Should().Equal(Cifrado(Texto).ParaBytes());
        (parecer.DecididoPorConta, parecer.DecididoPorNome, parecer.DecididoEm).Should().Be(("conta-da-banca", "Avaliadora de Teste", Instante));
        (parecer.BancaId, parecer.SubstituiId).Should().Be((c.Ato.Vinculos.BancaId, null));
    }

    [Fact(DisplayName = "O mesmo pedido grava um parecer por pessoa, antes de a fase do resultado começar")]
    public async Task EmitirAsync_VariasFavoraveisAntesDoInicioDaFase_GravaUmPorPessoa()
    {
        CenarioDoParecerDaClassificacao c = await CriarAsync();
        c.Fase.Inicio.Should().BeAfter(Instante);

        Result<ReciboDosPareceresDto> resultado = await c.Emissao().EmitirAsync(c.Comando([0, 1, 2, 3, 4]), Instante, default);

        resultado.Value!.QuantidadeDePareceres.Should().Be(5);
        c.Gravados.Select(static parecer => parecer.InscricaoId).Should().Equal(c.Pessoas[..5]);
        c.Gravados.Should().OnlyContain(static parecer => parecer.Sentido == SentidoDoMotivo.Favoravel);
        await c.Cifrador.DidNotReceiveWithAnyArgs().CifrarAsync(default!, default);
    }

    [Fact(DisplayName = "O texto do pedido é cifrado uma vez só, para todas as pessoas eliminadas pelas mesmas causas")]
    public async Task EmitirAsync_VariasDesfavoraveis_CifraUmaVez()
    {
        CenarioDoParecerDaClassificacao c = await CriarAsync();

        (await c.Emissao().EmitirAsync(c.Comando([5, 6, 7], c.MotivoDesfavoravel, texto: Texto), Instante, default)).IsSuccess.Should().BeTrue();

        c.Gravados.Should().HaveCount(3);
        await c.Cifrador.ReceivedWithAnyArgs(1).CifrarAsync(default!, default);
    }

    [Fact(DisplayName = "O motivo desfavorável genérico, sem itens nem texto, é aceito")]
    public async Task EmitirAsync_DesfavoravelSoComMotivo_Aceita()
    {
        CenarioDoParecerDaClassificacao c = await CriarAsync();

        (await c.Emissao().EmitirAsync(c.Comando([Eliminada], c.MotivoDesfavoravel), Instante, default)).IsSuccess.Should().BeTrue();

        c.Gravados.Single().ItensDescumpridos.Should().BeEmpty();
    }

    [Fact(DisplayName = "O parecer igual ao que ainda vale é recusado, venha de quem vier")]
    public async Task EmitirAsync_MesmoConteudoNoMesmoCalculo_Repetido()
    {
        CenarioDoParecerDaClassificacao c = await CriarAsync();
        c.ComVigentes(c.ParecerAnterior(c.Calculo, Eliminada, ["3.8", "9.2"], Texto));

        Result<ReciboDosPareceresDto> resultado = await c.Emissao().EmitirAsync(
            c.Comando([6, Eliminada], c.MotivoDesfavoravel, ["9.2", "3.8"], $" {Texto} "), Instante, default);

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(("inscricaoIds[1]", ParecerDaInscricaoErrorCodes.ParecerRepetido));
        c.Gravados.Should().BeEmpty();
    }

    [Theory(DisplayName = "O parecer com outro texto ou outros itens substitui o anterior")]
    [InlineData("3.8", "outro texto")]
    [InlineData("3.8", null)]
    [InlineData("9.2", Texto)]
    public async Task EmitirAsync_OutroConteudoNoMesmoCalculo_Substitui(string item, string? texto)
    {
        CenarioDoParecerDaClassificacao c = await CriarAsync();
        ParecerVigenteDaClassificacao anterior = c.ParecerAnterior(c.Calculo, Eliminada, ["3.8"], Texto);
        c.ComVigentes(anterior);

        (await c.Emissao().EmitirAsync(c.Comando([Eliminada], c.MotivoDesfavoravel, [item], texto), Instante, default)).IsSuccess.Should().BeTrue();

        c.Gravados.Single().SubstituiId.Should().Be(anterior.Parecer.Id);
    }

    [Fact(DisplayName = "Num cálculo novo, o mesmo conteúdo é registrado de novo e substitui o parecer do cálculo anterior")]
    public async Task EmitirAsync_MesmoConteudoEmCalculoNovo_Registra()
    {
        CenarioDoParecerDaClassificacao c = await CriarAsync();
        ParecerVigenteDaClassificacao anterior = c.ParecerAnterior(c.NovoCalculo(ResultadosDaClassificacaoDeTeste.ComMaisEliminadas(c.NoCalculo, 1)), Eliminada, texto: Texto);
        c.ComVigentes(anterior);

        (await c.Emissao().EmitirAsync(c.Comando([Eliminada], c.MotivoDesfavoravel, texto: Texto), Instante, default)).IsSuccess.Should().BeTrue();

        c.Gravados.Single().SubstituiId.Should().Be(anterior.Parecer.Id);
        await c.Cifrador.DidNotReceiveWithAnyArgs().DecifrarAsync(default!, default);
    }

    [Fact(DisplayName = "Os pareceres que guardam a mesma cifra são decifrados uma vez só")]
    public async Task EmitirAsync_VariosAnterioresComAMesmaCifra_DecifraCadaCifraUmaVez()
    {
        CenarioDoParecerDaClassificacao c = await CriarAsync();
        c.ComVigentes(c.ParecerAnterior(c.Calculo, 5, texto: Texto), c.ParecerAnterior(c.Calculo, 6, texto: Texto), c.ParecerAnterior(c.Calculo, 7, texto: "outro texto"));

        Result<ReciboDosPareceresDto> resultado = await c.Emissao().EmitirAsync(c.Comando([5, 6, 7], c.MotivoDesfavoravel, texto: Texto), Instante, default);

        resultado.Errors.Select(static erro => erro.Field).Should().Equal("inscricaoIds[0]", "inscricaoIds[1]");
        await c.Cifrador.ReceivedWithAnyArgs(2).DecifrarAsync(default!, default);
    }
}
