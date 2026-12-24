namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ConflitosDoInep;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Selecao.Application.Services.ConflitosDoInep;
using Unifesspa.UniPlus.Selecao.Application.Services.DecisaoDaHomologacao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class GravacaoDaDecisaoDoConflitoTests
{
    private readonly ICifradorDeTextoSensivel _cifrador = Substitute.For<ICifradorDeTextoSensivel>();
    private readonly IDecisoesDoConflitoDoInepRepository _decisoes = Substitute.For<IDecisoesDoConflitoDoInepRepository>();
    private readonly IUserContext _usuario = Substitute.For<IUserContext>();
    private readonly TextoSensivelCifrado _cifrado = TextoSensivelCifrado.Reidratar([1, 2, 3]);
    private static AvaliacaoDoConflito Avaliacao() => AvaliacaoDoConflito.Criar(Guid.NewGuid(), Guid.NewGuid(), new(Guid.NewGuid(), 1, Guid.NewGuid(), "GERAL", new(600m, 1m)));
    private GravacaoDaDecisaoDoConflito Servico() => new(_cifrador, new ComparacaoDoParecer(_cifrador), _decisoes, _usuario);
    private DecisaoDoConflitoDoInep Decisao(AvaliacaoDoConflito avaliacao) => DecisaoDoConflitoDoInep.Registrar(avaliacao, Guid.NewGuid(), Guid.NewGuid(), _cifrado, new("autora", "Pessoa fictícia", DateTimeOffset.UtcNow), substituiId: null).Value!;

    [Fact]
    public async Task GravarAsync_PrimeiraDecisao_NaoSubstitui()
    {
        AvaliacaoDoConflito avaliacao = Avaliacao();
        _cifrador.CifrarAsync(Arg.Any<TextoSensivel>(), default).Returns(_cifrado);
        _usuario.UserId.Returns("autora");
        DecisaoDoConflitoDoInep criada = await Servico().GravarAsync((avaliacao, false), Guid.NewGuid(), Guid.NewGuid(), TextoSensivel.Criar("Texto fictício"), DateTimeOffset.UtcNow, null, default);
        _decisoes.Received(1).Adicionar(criada);
        criada.SubstituiId.Should().BeNull();
    }

    [Fact]
    public async Task GravarAsync_ComVigente_Substitui()
    {
        AvaliacaoDoConflito avaliacao = Avaliacao();
        DecisaoDoConflitoDoInep anterior = Decisao(avaliacao);
        _cifrador.CifrarAsync(Arg.Any<TextoSensivel>(), default).Returns(_cifrado);
        _usuario.UserId.Returns("autora");
        await Servico().GravarAsync((avaliacao, false), Guid.NewGuid(), Guid.NewGuid(), TextoSensivel.Criar("Texto fictício"), DateTimeOffset.UtcNow, anterior.Id, default);
        _decisoes.Received(1).Adicionar(Arg.Is<DecisaoDoConflitoDoInep>(decisao => decisao.SubstituiId == anterior.Id));
    }

    [Fact]
    public async Task GravarAsync_Justificativa_GuardaCifrado()
    {
        _cifrador.CifrarAsync(Arg.Any<TextoSensivel>(), default).Returns(_cifrado);
        _usuario.UserId.Returns("autora");
        await Servico().GravarAsync((Avaliacao(), false), Guid.NewGuid(), Guid.NewGuid(), TextoSensivel.Criar("Texto fictício"), DateTimeOffset.UtcNow, null, default);
        _decisoes.Received(1).Adicionar(Arg.Is<DecisaoDoConflitoDoInep>(decisao => decisao.Justificativa == _cifrado));
        _cifrado.ParaBytes().Should().NotEqual(System.Text.Encoding.UTF8.GetBytes("Texto fictício"));
    }

    [Theory]
    [InlineData("Outro texto", false)]
    [InlineData("Texto fictício", true)]
    public async Task ConferirVigenteAsync_MesmaLinha_ComparaTexto(string texto, bool esperado)
    {
        DecisaoDoConflitoDoInep vigente = Decisao(Avaliacao());
        _decisoes.ObterVigenteAsync(default, default, default).Returns(vigente);
        _cifrador.DecifrarAsync(_cifrado, default).Returns(TextoSensivel.Criar("Texto fictício"));
        (DecisaoDoConflitoDoInep? encontrada, bool repetida) = await Servico().ConferirVigenteAsync(default, default, true, Linha(vigente.LinhaDoConflitoId), TextoSensivel.Criar(texto), default);
        encontrada.Should().BeSameAs(vigente);
        repetida.Should().Be(esperado);
    }

    [Fact]
    public async Task ConferirVigenteAsync_SemVigente_RetornaNuloEFalso()
    {
        (DecisaoDoConflitoDoInep? vigente, bool repetida) = await Servico().ConferirVigenteAsync(default, default, true, Linha(Guid.NewGuid()), TextoSensivel.Criar("Texto"), default);
        vigente.Should().BeNull();
        repetida.Should().BeFalse();
    }

    [Fact]
    public async Task ConferirVigenteAsync_OutraLinha_NaoComparaTexto()
    {
        DecisaoDoConflitoDoInep anterior = Decisao(Avaliacao());
        _decisoes.ObterVigenteAsync(default, default, default).Returns(anterior);
        (DecisaoDoConflitoDoInep? vigente, bool repetida) = await Servico().ConferirVigenteAsync(default, default, true, Linha(Guid.NewGuid()), TextoSensivel.Criar("Texto"), default);
        vigente.Should().BeSameAs(anterior);
        repetida.Should().BeFalse();
        await _cifrador.DidNotReceiveWithAnyArgs().DecifrarAsync(default!, default);
    }

    [Theory]
    [InlineData(false, true, true)]
    [InlineData(true, false, true)]
    public async Task ConferirVigenteAsync_DadosAusentes_NaoConsulta(bool atual, bool temLinha, bool temTexto)
    {
        LinhaDoConflito? linha = temLinha ? Linha(Guid.NewGuid()) : null;
        TextoSensivel? texto = temTexto ? TextoSensivel.Criar("Texto") : null;
        (DecisaoDoConflitoDoInep? vigente, bool repetida) = await Servico().ConferirVigenteAsync(default, default, atual, linha, texto, default);
        vigente.Should().BeNull();
        repetida.Should().BeFalse();
        await _decisoes.DidNotReceiveWithAnyArgs().ObterVigenteAsync(default, default, default);
    }

    [Fact]
    public async Task ConferirVigenteAsync_SemJustificativaValida_ConsultaAEscolhaVigenteSemCompararOTexto()
    {
        (DecisaoDoConflitoDoInep? vigente, bool repetida) = await Servico().ConferirVigenteAsync(default, default, true, Linha(Guid.NewGuid()), null, default);
        vigente.Should().BeNull();
        repetida.Should().BeFalse();
        await _decisoes.Received(1).ObterVigenteAsync(default, default, default);
        await _cifrador.DidNotReceiveWithAnyArgs().DecifrarAsync(default!, default);
    }

    private static LinhaDoConflito Linha(Guid id) => new(id, 1, "fictício", [], []);
}
