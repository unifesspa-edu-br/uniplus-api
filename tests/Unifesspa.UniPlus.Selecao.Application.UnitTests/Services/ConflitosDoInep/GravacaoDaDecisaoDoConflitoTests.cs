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
        DecisaoDoConflitoDoInep criada = await Servico().GravarAsync(avaliacao, Guid.NewGuid(), Guid.NewGuid(), TextoSensivel.Criar("Texto fictício"), DateTimeOffset.UtcNow, default);
        _decisoes.Received(1).Adicionar(criada);
        criada.SubstituiId.Should().BeNull();
    }

    [Fact]
    public async Task GravarAsync_ComVigente_Substitui()
    {
        AvaliacaoDoConflito avaliacao = Avaliacao();
        DecisaoDoConflitoDoInep anterior = Decisao(avaliacao);
        _decisoes.ObterVigenteAsync(avaliacao.OcorrenciaId, avaliacao.OfertaCursoId, default).Returns((anterior, avaliacao));
        _cifrador.CifrarAsync(Arg.Any<TextoSensivel>(), default).Returns(_cifrado);
        _usuario.UserId.Returns("autora");
        await Servico().GravarAsync(avaliacao, Guid.NewGuid(), Guid.NewGuid(), TextoSensivel.Criar("Texto fictício"), DateTimeOffset.UtcNow, default);
        _decisoes.Received(1).Adicionar(Arg.Is<DecisaoDoConflitoDoInep>(decisao => decisao.SubstituiId == anterior.Id));
    }

    [Fact]
    public async Task GravarAsync_Justificativa_GuardaCifrado()
    {
        _cifrador.CifrarAsync(Arg.Any<TextoSensivel>(), default).Returns(_cifrado);
        _usuario.UserId.Returns("autora");
        await Servico().GravarAsync(Avaliacao(), Guid.NewGuid(), Guid.NewGuid(), TextoSensivel.Criar("Texto fictício"), DateTimeOffset.UtcNow, default);
        _decisoes.Received(1).Adicionar(Arg.Is<DecisaoDoConflitoDoInep>(decisao => decisao.Justificativa == _cifrado));
        _cifrado.ParaBytes().Should().NotEqual(System.Text.Encoding.UTF8.GetBytes("Texto fictício"));
    }

    [Theory]
    [InlineData("Outro texto", false)]
    [InlineData("Texto fictício", true)]
    public async Task EhRepeticaoDaVigenteAsync_MesmaLinha_ComparaTexto(string texto, bool esperado)
    {
        _cifrador.DecifrarAsync(_cifrado, default).Returns(TextoSensivel.Criar("Texto fictício"));
        bool resultado = await Servico().EhRepeticaoDaVigenteAsync(TextoSensivel.Criar(texto), 1, (Decisao(Avaliacao()), 1), default);
        resultado.Should().Be(esperado);
    }

    [Fact]
    public async Task EhRepeticaoDaVigenteAsync_SemVigente_NaoRepete()
    {
        bool resultado = await Servico().EhRepeticaoDaVigenteAsync(TextoSensivel.Criar("Texto fictício"), 1, vigente: null, default);
        resultado.Should().BeFalse();
    }
}
