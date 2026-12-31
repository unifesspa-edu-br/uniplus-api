namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed partial class RegistroDaSubstituicaoNaBancaTests
{
    [Fact]
    public async Task Registrar_ComGravacao_PublicaBanca()
    {
        Cenario c = new();
        (Result<Guid> resultado, IEnumerable<object> mensagens) = await c.Servico.Handle(c.Comando, default);
        resultado.IsSuccess.Should().BeTrue();
        RefazerConvitesDasBancas pedido = mensagens.Should().ContainSingle().Which.Should().BeOfType<RefazerConvitesDasBancas>().Which;
        pedido.ProcessoSeletivoId.Should().Be(c.Comando.ProcessoId);
        pedido.BancaIds.Should().Equal(c.Comando.BancaId);
    }

    [Fact]
    public async Task Registrar_GravacaoRecusada_NaoPublica()
    {
        Cenario c = new();
        c.FalharAoSalvar("ex_substituicoes_na_banca_periodo");
        (Result<Guid> resultado, IEnumerable<object> mensagens) = await c.Servico.Handle(c.Comando, default);
        resultado.IsFailure.Should().BeTrue();
        mensagens.Should().BeEmpty();
    }

    [Fact]
    public async Task Registrar_SemAcesso_NaoPublica()
    {
        Cenario c = new();
        c.Acesso.ExigirAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.Negado);
        (Result<Guid> resultado, IEnumerable<object> mensagens) = await c.Servico.Handle(c.Comando, default);
        resultado.IsFailure.Should().BeTrue();
        mensagens.Should().BeEmpty();
    }

    [Fact]
    public async Task Registrar_SemAcesso_NaoCarregaComposicao()
    {
        Cenario c = new();
        c.Acesso.ExigirAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.Negado);
        Result<Guid> resultado = await c.Registrar();
        resultado.Error!.Code.Should().Be(ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada);
        await c.Repositorio.DidNotReceiveWithAnyArgs().ObterParaAlterarDesignacoesESubstituicoesAsync(default, default, default, default, default);
        await c.Repositorio.DidNotReceiveWithAnyArgs().TravarParaEncaminharAsync(default, default!, default);
        await c.Atuacoes.DidNotReceiveWithAnyArgs().ObterEmOutrasBancasAsync(default, default, default!, default!, default);
    }

    [Fact]
    public async Task Registrar_DadosValidos_GravaEDevolveId()
    {
        Cenario c = new();
        Result<Guid> resultado = await c.Registrar();
        resultado.IsSuccess.Should().BeTrue();
        c.Repositorio.Received(1).AdicionarSubstituicao(Arg.Is<SubstituicaoNaBanca>(s => s.Id == resultado.Value));
        await c.Unidade.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Registrar_MotivoInvalido_NaoExpoeTexto()
    {
        Cenario c = new();
        RegistrarSubstituicaoNaBancaCommand comando = c.Comando with { Dados = c.Comando.Dados with { Motivo = "motivo\0sigiloso" } };
        comando.ToString().Should().NotContain(comando.Dados.Motivo);
        Result<Guid> resultado = (await c.Servico.Handle(comando, CancellationToken.None)).Resposta;
        resultado.Error!.Code.Should().Be(ComposicaoDaBancaErrorCodes.MotivoInvalido);
        resultado.Error.ToString().Should().NotContain(comando.Dados.Motivo);
        await c.Cifrador.DidNotReceiveWithAnyArgs().CifrarAsync(default!, default);
    }

    [Theory]
    [InlineData("ex_substituicoes_na_banca_periodo", true)]
    [InlineData("ex_substituicoes_na_banca_substituta_periodo", false)]
    public async Task Registrar_RestricaoDeExclusao_RecusaPeriodo(string restricao, bool substituida)
    {
        Cenario c = new();
        c.FalharAoSalvar(restricao);
        Result<Guid> resultado = await c.Registrar();
        resultado.Error!.Code.Should().Be(ComposicaoDaBancaErrorCodes.PeriodoSobreposto);
        resultado.Error.Message.Should().Contain((substituida ? c.Comando.SubstituidaId : c.Comando.Substituta.DesignacaoId).ToString());
        c.Unidade.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Fact]
    public async Task Registrar_ConflitoDeRevisao_DescartaERecusa()
    {
        Cenario c = new();
        c.Unidade.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).Returns<Task<int>>(_ => throw new DbUpdateConcurrencyException());
        Result<Guid> resultado = await c.Registrar();
        resultado.Error!.Code.Should().Be(ComposicaoDaBancaErrorCodes.ConflitoDeConcorrencia);
        c.Unidade.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Fact]
    public async Task Registrar_RestricaoDesconhecida_PropagaExcecao()
    {
        Cenario c = new();
        c.FalharAoSalvar("desconhecida");
        await Assert.ThrowsAsync<DbUpdateException>(() => c.Registrar());
    }
}
