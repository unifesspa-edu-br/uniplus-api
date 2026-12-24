namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ApontamentosDaClassificacao;

using AwesomeAssertions;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ApontamentosDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ApontamentosDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static CenarioDoApontamento;

public sealed class RegistroDoApontamentoDeErroTests
{
    private const int ForaDoCalculo = 9;

    [Theory(DisplayName = "O erro do cálculo inteiro e o de uma pessoa num curso são gravados com o texto cifrado")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RegistrarAsync_PedidoAceito_GravaCifrado(bool deUmaPessoa)
    {
        CenarioDoApontamento c = await CriarAsync();
        PessoaNoCurso? pessoa = deUmaPessoa ? c.NoCurso(1) : null;

        Result<ReciboDoApontamentoDto> resultado = await RegistrarAsync(c, c.Comando(pessoa));

        ErroApontadoNoCalculo gravado = c.Gravados.Should().ContainSingle().Which;
        resultado.Value.Should().Be(new ReciboDoApontamentoDto(gravado.Id, CenarioDoParecerDaClassificacao.Instante));
        (gravado.CalculoId, gravado.BancaId).Should().Be((c.Banca.Calculo.Id, c.Banca.Ato.Vinculos.BancaId));
        (gravado.InscricaoId, gravado.OfertaCursoOrigemId).Should().Be((pessoa?.InscricaoId, pessoa?.OfertaCursoOrigemId));
        (gravado.ApontadoPorConta, gravado.ApontadoPorNome).Should().Be(("conta-da-banca", "Avaliadora de Teste"));
        gravado.TextoDoErro.ParaBytes().Should().Equal(CenarioDoParecerDaClassificacao.Cifrado(Texto).ParaBytes());
    }

    [Theory(DisplayName = "Publicado o resultado do item do cálculo, o apontamento é recusado; o de outro item não impede")]
    [InlineData("PRELIMINAR", true)]
    [InlineData("DEFINITIVO", false)]
    public async Task RegistrarAsync_ResultadoPublicado_RecusaSoODoItem(string papelPublicado, bool recusa)
    {
        CenarioDoApontamento c = await CriarAsync();
        c.Banca.Publicar(c.Banca.Calculo.ItemDoEdital.Replace("PRELIMINAR", papelPublicado, StringComparison.Ordinal));

        Result<ReciboDoApontamentoDto> resultado = await RegistrarAsync(c, c.Comando());

        resultado.IsFailure.Should().Be(recusa);
        c.Gravados.Should().HaveCount(recusa ? 0 : 1);
        if (recusa)
            resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(ApontamentoDaClassificacaoErrorCodes.ResultadoJaPublicado);
    }

    [Fact(DisplayName = "Publicado o resultado, a recusa sai junto com a da pessoa")]
    public async Task RegistrarAsync_PublicadoEPessoaForaDoCalculo_AsDuasRecusas()
    {
        CenarioDoApontamento c = await CriarAsync();
        c.Banca.Publicar(c.Banca.Calculo.ItemDoEdital);

        await DeveRecusarAsync(c, c.Comando(c.NoCurso(ForaDoCalculo)),
            (null, ApontamentoDaClassificacaoErrorCodes.ResultadoJaPublicado),
            ("inscricaoId", ParecerDaInscricaoErrorCodes.InscricaoNaoDisponivel));
    }

    [Fact(DisplayName = "Se a publicação do item não se lê, o apontamento é recusado em vez de tratar como não publicado")]
    public async Task RegistrarAsync_PublicacaoIlegivel_Recusa()
    {
        CenarioDoApontamento c = await CriarAsync();
        c.Banca.TornarAPublicacaoIlegivel();

        await DeveRecusarAsync(c, c.Comando(), (null, ErrosCodecEnvelope.IntegridadeViolada));
    }

    [Fact(DisplayName = "O texto, o par incompleto e o cálculo não informado saem juntos")]
    public async Task RegistrarAsync_DeclaracaoInvalida_JuntaAsRecusas()
    {
        CenarioDoApontamento c = await CriarAsync();
        ApontarErroNaClassificacaoCommand comando = c.Comando(calculoId: Guid.Empty) with { Pedido = new(Guid.NewGuid(), null, " ") };

        await DeveRecusarAsync(c, comando,
            ("textoDoErro", ApontamentoDaClassificacaoErrorCodes.TextoInvalido),
            ("ofertaCursoOrigemId", ApontamentoDaClassificacaoErrorCodes.AlvoIncompleto),
            ("calculoId", ParecerDaClassificacaoErrorCodes.CalculoInformadoInvalido));
    }

    [Fact(DisplayName = "Com outra versão do edital, nem o cálculo, nem a pessoa, nem a repetição se conferem")]
    public async Task RegistrarAsync_VersaoMudou_DispensaCalculoPessoaERepeticao()
    {
        CenarioDoApontamento c = await CriarAsync();

        await DeveRecusarAsync(c, c.Comando(c.NoCurso(ForaDoCalculo), "", ato: c.AtoDeOutraVersao()),
            ("textoDoErro", ApontamentoDaClassificacaoErrorCodes.TextoInvalido),
            (null, AtoDaBancaErrorCodes.ConfiguracaoMudou));

        await c.Banca.Calculos.DidNotReceiveWithAnyArgs().LerAsync(default, default, default!, default);
    }

    [Theory(DisplayName = "O cálculo inexistente e o substituído dispensam a pessoa e a repetição")]
    [InlineData(true, ParecerDaClassificacaoErrorCodes.CalculoInformadoInvalido)]
    [InlineData(false, ParecerDaClassificacaoErrorCodes.CalculoSubstituido)]
    public async Task RegistrarAsync_CalculoRecusado_DispensaAPessoa(bool inexistente, string codigo)
    {
        CenarioDoApontamento c = await CriarAsync();
        c.Banca.MaisRecente(Guid.NewGuid());

        await DeveRecusarAsync(c, c.Comando(c.NoCurso(ForaDoCalculo), calculoId: inexistente ? Guid.NewGuid() : null), ("calculoId", codigo));
    }

    [Theory(DisplayName = "Pessoa que a banca não alcança, fora do cálculo ou em outro curso recebe a mesma recusa, sem procurar repetição")]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    public async Task RegistrarAsync_PessoaIndisponivel_NaoRevelaNada(bool foraDoAlcance, bool foraDoCalculo, bool outroCurso)
    {
        CenarioDoApontamento c = await CriarAsync();
        if (foraDoAlcance)
            c.Banca.Disponibilizar([.. c.Banca.Pessoas.Where((_, indice) => indice != 1)]);
        PessoaNoCurso pessoa = c.NoCurso(foraDoCalculo ? ForaDoCalculo : 1);
        c.ComAbertos(c.Apontado(c.NoCurso(1)));

        Result<ReciboDoApontamentoDto> resultado = await RegistrarAsync(
            c, c.Comando(outroCurso ? pessoa with { OfertaCursoOrigemId = Guid.NewGuid() } : pessoa));

        FieldError recusa = resultado.Errors.Should().ContainSingle().Which;
        (recusa.Field, recusa.Error.Code, recusa.Error.Message).Should().Be(
            ("inscricaoId", ParecerDaInscricaoErrorCodes.InscricaoNaoDisponivel, "A inscrição não está disponível neste curso para o apontamento."));
        await c.Apontamentos.DidNotReceiveWithAnyArgs().ListarSemEncerramentoAsync(default, default, default);
        await c.Banca.Cifrador.DidNotReceiveWithAnyArgs().DecifrarAsync(default!, default);
    }

    [Theory(DisplayName = "O mesmo texto sobre o mesmo alvo é recusado; outro texto é aceito")]
    [InlineData(false, Texto, true)]
    [InlineData(true, "  " + Texto + " ", true)]
    [InlineData(true, "outro erro", false)]
    public async Task RegistrarAsync_Repeticao_ComparaOTextoDosAbertos(bool deUmaPessoa, string texto, bool recusa)
    {
        CenarioDoApontamento c = await CriarAsync();
        PessoaNoCurso? pessoa = deUmaPessoa ? c.NoCurso(1) : null;
        c.ComAbertos(c.Apontado(pessoa));

        Result<ReciboDoApontamentoDto> resultado = await RegistrarAsync(c, c.Comando(pessoa, texto));

        (resultado.Errors ?? []).Select(static r => (r.Field, r.Error.Code))
            .Should().Equal(recusa ? [("textoDoErro", ApontamentoDaClassificacaoErrorCodes.Repetido)] : []);
        c.Gravados.Should().HaveCount(recusa ? 0 : 1);
        await c.Apontamentos.Received(1).ListarSemEncerramentoAsync(c.Banca.Calculo.Id, pessoa, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Quem deixou de integrar a banca recebe só essa recusa, sem o cálculo nem os outros apontamentos serem consultados")]
    public async Task RegistrarAsync_DesignacaoPerdida_RecusaSozinha()
    {
        CenarioDoApontamento c = await CriarAsync();
        c.Banca.Decidir(ResultadoDoAcesso.Negado);
        c.ComAbertos(c.Apontado());

        await DeveRecusarAsync(c, c.Comando(texto: " "), (null, AtoDaBancaErrorCodes.DesignacaoMudou));

        await c.Banca.Calculos.DidNotReceiveWithAnyArgs().LerAsync(default, default, default!, default);
        await c.Apontamentos.DidNotReceiveWithAnyArgs().ListarSemEncerramentoAsync(default, default, default);
    }

    [Fact(DisplayName = "Se o texto anterior não puder ser aberto, o pedido falha e nada é gravado")]
    public async Task RegistrarAsync_FalhaAoAbrirOAnterior_NaoGrava()
    {
        CenarioDoApontamento c = await CriarAsync();
        c.ComAbertos(c.Apontado());
        c.Banca.Cifrador.DecifrarAsync(Arg.Any<TextoSensivelCifrado>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("cifra indisponível"));

        await FluentActions.Awaiting(() => RegistrarAsync(c, c.Comando())).Should().ThrowAsync<InvalidOperationException>();

        c.Gravados.Should().BeEmpty();
    }

    private static Task<Result<ReciboDoApontamentoDto>> RegistrarAsync(CenarioDoApontamento c, ApontarErroNaClassificacaoCommand comando) =>
        c.Registro().RegistrarAsync(comando, CenarioDoParecerDaClassificacao.Instante, CancellationToken.None);

    private static async Task DeveRecusarAsync(
        CenarioDoApontamento c, ApontarErroNaClassificacaoCommand comando, params (string? Campo, string Codigo)[] recusas)
    {
        Result<ReciboDoApontamentoDto> resultado = await RegistrarAsync(c, comando);

        resultado.Errors.Select(static r => (r.Field, r.Error.Code)).Should().Equal(recusas);
        resultado.Errors.Should().OnlyContain(static r => !r.Error.Message.Contains(Texto, StringComparison.Ordinal));
        c.Gravados.Should().BeEmpty();
    }
}
