namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DecisaoDaHomologacao;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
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
    public async Task GravarAsync_ComCalculados_GravaAntesDasDecisoes()
    {
        CenarioGravacao c = await CenarioGravacao.CriarAsync();
        c.Calculados.Add(new(c.Ids[0], 1, "DADO", JsonSerializer.SerializeToElement(1), DateOnly.MinValue));
        await c.GravarAsync();
        Received.InOrder(() => { _ = c.Dados.GravarAsync(Arg.Any<IReadOnlyList<DadoCalculadoAGravar>>(), c.Instante, default); c.Decisoes.Adicionar(Arg.Any<DecisaoDaHomologacaoDaInscricao>()); c.Decisoes.Adicionar(Arg.Any<DecisaoDaHomologacaoDaInscricao>()); });
    }

    [Fact]
    public async Task GravarAsync_Sucesso_ReciboMinimoEAutoriaDoContexto()
    {
        CenarioGravacao c = await CenarioGravacao.CriarAsync();
        Unifesspa.UniPlus.Kernel.Results.Result<Unifesspa.UniPlus.Selecao.Application.DTOs.DecisoesDaHomologacao.ReciboDasDecisoesDto> resultado = await c.GravarAsync("INDEFERIDA", "texto sentinela");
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
    internal readonly IGravacaoDosDadosCalculadosDoEnquadramento Dados = Substitute.For<IGravacaoDosDadosCalculadosDoEnquadramento>();
    internal readonly IUserContext Usuario = Substitute.For<IUserContext>();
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
        c.Dados.GravarAsync(Arg.Any<IReadOnlyList<DadoCalculadoAGravar>>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(Array.Empty<Guid>());
        c.Cifrador.CifrarAsync(Arg.Any<TextoSensivel>(), Arg.Any<CancellationToken>()).Returns(TextoSensivelCifrado.Reidratar([1]));
        return c;
    }

    internal Task<Unifesspa.UniPlus.Kernel.Results.Result<Unifesspa.UniPlus.Selecao.Application.DTOs.DecisoesDaHomologacao.ReciboDasDecisoesDto>> GravarInvalidoAsync()
    {
        GravacaoDasDecisoes servico = new(Cifrador, Decisoes, Dados, Usuario, Substitute.For<IUnitOfWork>());
        InscricoesAptas aptas = new([new(0, InscricoesDaApuracaoTests.Resumo(Ids[0]))], Vigentes, Calculados, []);
        PedidoDaDecisao pedido = new((ResultadoDaDecisaoDaHomologacao)999, Guid.NewGuid(), Ids, "texto sentinela");
        return servico.GravarAsync(pedido, _condicoes, aptas, _ato.Ato, Instante, default);
    }

    internal Task<Unifesspa.UniPlus.Kernel.Results.Result<Unifesspa.UniPlus.Selecao.Application.DTOs.DecisoesDaHomologacao.ReciboDasDecisoesDto>> GravarAsync(string resultado = "DEFERIDA", string? texto = null, Guid? motivo = null)
    {
        GravacaoDasDecisoes servico = new(Cifrador, Decisoes, Dados, Usuario, Substitute.For<IUnitOfWork>());
        InscricoesAptas aptas = new([new(0, InscricoesDaApuracaoTests.Resumo(Ids[0])), new(1, InscricoesDaApuracaoTests.Resumo(Ids[1]))], Vigentes, Calculados, []);
        return servico.GravarAsync(PedidoDaDecisao.De(resultado, motivo ?? Guid.NewGuid(), Ids, texto), _condicoes, aptas, _ato.Ato, Instante, default);
    }
}
