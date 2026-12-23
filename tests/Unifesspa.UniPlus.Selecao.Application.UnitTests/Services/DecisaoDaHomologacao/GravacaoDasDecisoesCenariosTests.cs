namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DecisaoDaHomologacao;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.DecisoesDaHomologacao;
using Unifesspa.UniPlus.Selecao.Application.Services.DecisaoDaHomologacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class GravacaoDasDecisoesCenariosTests
{
    [Fact]
    public async Task GravarAsync_PrimeiraDecisao_NaoSubstituiOutra()
    {
        CenarioGravacao c = await CenarioGravacao.CriarAsync();
        await c.GravarAsync();
        c.Registros.Should().OnlyContain(x => x.SubstituiId == null);
        c.Registros.Should().HaveCount(2);
    }

    [Fact]
    public async Task GravarAsync_DecisaoVigente_RegistraSubstituicao()
    {
        CenarioGravacao c = await CenarioGravacao.CriarAsync();
        Guid anterior = Guid.NewGuid();
        c.Vigentes[c.Ids[0]] = new(anterior, ResultadoDaDecisaoDaHomologacao.Indeferida, Guid.NewGuid(), null, default);
        await c.GravarAsync();
        c.Registros.Single(x => x.InscricaoId == c.Ids[0]).SubstituiId.Should().Be(anterior);
    }

    [Fact]
    public async Task GravarAsync_TextoEmVariasInscricoes_CifraUmaVezEReutiliza()
    {
        CenarioGravacao c = await CenarioGravacao.CriarAsync();
        TextoSensivelCifrado cifrado = TextoSensivelCifrado.Reidratar([1, 2]);
        c.Cifrador.CifrarAsync(Arg.Any<TextoSensivel>(), Arg.Any<CancellationToken>()).Returns(cifrado);
        await c.GravarAsync("INDEFERIDA", "texto sentinela");
        await c.Cifrador.Received(1).CifrarAsync(Arg.Any<TextoSensivel>(), Arg.Any<CancellationToken>());
        c.Registros.Should().HaveCount(2).And.OnlyContain(x => x.TextoComplementar == cifrado);
    }

    [Fact]
    public async Task GravarAsync_DeferimentoSemTexto_NaoCifra()
    {
        CenarioGravacao c = await CenarioGravacao.CriarAsync();
        await c.GravarAsync();
        await c.Cifrador.DidNotReceiveWithAnyArgs().CifrarAsync(default!, default);
    }

    [Fact]
    public async Task GravarAsync_ComCalculados_SalvaTudoESoDepoisAvancaAsRevisoes()
    {
        CenarioGravacao c = await CenarioGravacao.CriarAsync();
        c.Calculados.Add(new(c.Ids[0], 1, "DADO", JsonSerializer.SerializeToElement(1), DateOnly.MinValue));
        await c.GravarAsync();
        Received.InOrder(() =>
        {
            _ = c.Dados.PrepararAsync(Arg.Any<IReadOnlyList<DadoCalculadoAGravar>>(), c.Instante, default);
            c.Decisoes.Adicionar(Arg.Any<DecisaoDaHomologacaoDaInscricao>());
            c.Decisoes.Adicionar(Arg.Any<DecisaoDaHomologacaoDaInscricao>());
            _ = c.Unidade.SalvarAlteracoesAsync(default);
            _ = c.Dados.TentarAvancarRevisoesAsync(c.RevisoesLidas, default);
        });
        c.Unidade.DidNotReceive().DescartarAlteracoesNaoSalvas();
    }

    [Fact]
    public async Task GravarAsync_RevisaoNaoAvanca_DevolveOConflitoEDescarta()
    {
        CenarioGravacao c = await CenarioGravacao.CriarAsync();
        c.Dados.TentarAvancarRevisoesAsync(default!, default).ReturnsForAnyArgs(false);
        DeveSerOConflito(await c.GravarAsync(), c);
        await c.Unidade.Received(1).SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task GravarAsync_ConflitoAoSalvar_NaoAvancaRevisoes()
    {
        CenarioGravacao c = await CenarioGravacao.CriarAsync();
        c.Unidade.SalvarAlteracoesAsync(default).ThrowsAsyncForAnyArgs(new DbUpdateConcurrencyException());
        DeveSerOConflito(await c.GravarAsync(), c);
        await c.Dados.DidNotReceiveWithAnyArgs().TentarAvancarRevisoesAsync(default!, default);
    }

    private static void DeveSerOConflito(Result<ReciboDasDecisoesDto> resultado, CenarioGravacao c)
    {
        resultado.Error!.Code.Should().Be("uniplus.concorrencia.conflito");
        resultado.Error.Message.Should().NotContain(c.Ids[0].ToString());
        c.Unidade.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Fact]
    public async Task GravarAsync_Sucesso_ReciboMinimoEAutoriaDoContexto()
    {
        CenarioGravacao c = await CenarioGravacao.CriarAsync();
        Result<ReciboDasDecisoesDto> resultado = await c.GravarAsync("INDEFERIDA", "texto sentinela");
        resultado.Value!.QuantidadeDeDecisoes.Should().Be(2);
        resultado.Value.DecididoEm.Should().Be(c.Instante);
        resultado.Value.ToString().Should().NotContain("texto sentinela").And.NotContain(c.Ids[0].ToString()).And.NotContain("usuario");
        c.Registros.Should().OnlyContain(x => x.DecididoPor == "usuario" && x.DecididoPorNome == "Nome" && x.DecididoEm == c.Instante);
    }

    [Fact]
    public async Task GravarAsync_ParecerInvalido_LancaSemDadosDoPedido()
    {
        CenarioGravacao c = await CenarioGravacao.CriarAsync();
        Func<Task> acao = async () => await c.GravarInvalidoAsync();
        InvalidOperationException excecao = (await acao.Should().ThrowAsync<InvalidOperationException>()).Which;
        excecao.Message.Should().NotContain(c.Ids[0].ToString()).And.NotContain("texto sentinela");
    }
}

internal sealed class CenarioGravacao
{
    internal readonly ICifradorDeTextoSensivel Cifrador = Substitute.For<ICifradorDeTextoSensivel>();
    internal readonly IDecisoesDaHomologacaoRepository Decisoes = Substitute.For<IDecisoesDaHomologacaoRepository>();
    internal readonly IGravacaoDosDadosCalculados Dados = Substitute.For<IGravacaoDosDadosCalculados>();
    internal readonly IUserContext Usuario = Substitute.For<IUserContext>();
    internal readonly IUnitOfWork Unidade = Substitute.For<IUnitOfWork>();
    internal readonly Dictionary<Guid, int> RevisoesLidas = [];
    internal readonly List<DecisaoDaHomologacaoDaInscricao> Registros = [];
    internal readonly Dictionary<Guid, DecisaoVigenteDaInscricao> Vigentes = [];
    internal readonly List<DadoCalculadoAGravar> Calculados = [];
    internal readonly Guid[] Ids = [Guid.NewGuid(), Guid.NewGuid()];
    internal readonly DateTimeOffset Instante = CenarioDosProdutosPrevistos.Agora;
    private readonly CenarioDaConferenciaDoAto _ato = new();
    private CondicoesDoAto _condicoes = null!;

    internal static async Task<CenarioGravacao> CriarAsync()
    {
        CenarioGravacao c = new();
        await c._ato.PrepararAsync();
        c._condicoes = await c._ato.ConferirAsync(Guid.NewGuid());
        c.Usuario.UserId.Returns("usuario");
        c.Usuario.NomeCompleto.Returns("Nome");
        c.Decisoes.When(x => x.Adicionar(Arg.Any<DecisaoDaHomologacaoDaInscricao>())).Do(x => c.Registros.Add(x.Arg<DecisaoDaHomologacaoDaInscricao>()));
        c.RevisoesLidas[c.Ids[0]] = 1;
        c.Dados.PrepararAsync(default!, default, default).ReturnsForAnyArgs(c.RevisoesLidas);
        c.Dados.TentarAvancarRevisoesAsync(default!, default).ReturnsForAnyArgs(true);
        c.Cifrador.CifrarAsync(Arg.Any<TextoSensivel>(), Arg.Any<CancellationToken>()).Returns(TextoSensivelCifrado.Reidratar([1]));
        return c;
    }

    internal Task<Result<ReciboDasDecisoesDto>> GravarInvalidoAsync()
    {
        GravacaoDasDecisoes servico = new(Cifrador, Decisoes, Dados, Usuario, Unidade);
        InscricoesAptas aptas = new([new(0, InscricoesDaApuracaoTests.Resumo(Ids[0]))], Vigentes, Calculados, []);
        PedidoDaDecisao pedido = new((ResultadoDaDecisaoDaHomologacao)999, Guid.NewGuid(), Ids, "texto sentinela");
        return servico.GravarAsync(pedido, _condicoes, aptas, _ato.Ato, Instante, default);
    }

    internal Task<Result<ReciboDasDecisoesDto>> GravarAsync(string resultado = "DEFERIDA", string? texto = null, Guid? motivo = null)
    {
        GravacaoDasDecisoes servico = new(Cifrador, Decisoes, Dados, Usuario, Unidade);
        InscricoesAptas aptas = new([new(0, InscricoesDaApuracaoTests.Resumo(Ids[0])), new(1, InscricoesDaApuracaoTests.Resumo(Ids[1]))], Vigentes, Calculados, []);
        return servico.GravarAsync(PedidoDaDecisao.De(resultado, motivo ?? Guid.NewGuid(), Ids, texto), _condicoes, aptas, _ato.Ato, Instante, default);
    }
}
