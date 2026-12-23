namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PreAnalise;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ReservaDosCadastrosTests
{
    private static readonly DateTimeOffset Instante = new(2027, 1, 4, 12, 0, 0, TimeSpan.Zero);

    private readonly ICadastrosDaBancaReader _reader = Substitute.For<ICadastrosDaBancaReader>();
    private readonly IDesignacoesDeQuemAvaliaRepository _designacoes = Substitute.For<IDesignacoesDeQuemAvaliaRepository>();
    private readonly BancaDaEtapa _analise = BancaQueAvaliaCadastrosDeTeste.Criar();
    private readonly BancaDaEtapa _preAnalise = BancaDePreAnaliseDeTeste.Criar();
    private readonly DesignacaoNaBanca _quem;

    public ReservaDosCadastrosTests()
    {
        _quem = DesignacaoNaBanca.Criar(_analise.Id, new PessoaDaBanca("emissor-de-teste", "quem-pre-analisou"),
            TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, Instante);
        _designacoes.ListarEmExercicioAsync(
            Arg.Is<IReadOnlyCollection<Guid>>(bancas => bancas.SequenceEqual(new[] { _analise.Id })), Instante, Arg.Any<CancellationToken>()).Returns([_quem]);
    }

    [Fact]
    public async Task Ler_VariosCadastros_ReservaSoOsConcluidosDaConvocacaoENaBancaDaPreAnalise()
    {
        ConfiguracaoPublicada versao = ConfiguracaoComPreAnaliseLigadaDeTeste.Com(_analise, _preAnalise);
        CadastroLivre concluido = new(Guid.CreateVersion7(), Guid.CreateVersion7(), versao);
        CadastroLivre deOutraBanca = new(Guid.CreateVersion7(), Guid.CreateVersion7(), versao);
        CadastroLivre semConclusao = new(Guid.CreateVersion7(), Guid.CreateVersion7(), versao);
        Concluidas(Conclusao(concluido.ConvocacaoId, _preAnalise.Id), Conclusao(deOutraBanca.ConvocacaoId, Guid.CreateVersion7()));

        IReadOnlyDictionary<Guid, ReservaDoCadastro> reservados = await LerAsync(concluido, deOutraBanca, semConclusao);

        reservados.Keys.Should().Equal(concluido.AvaliacaoId);
        reservados[concluido.AvaliacaoId].Designacoes.Should().Equal(_quem.Id);
        await _reader.ReceivedWithAnyArgs(1).ListarQuemConcluiuAPreAnaliseAsync(default!, default!, default);
    }

    [Fact]
    public async Task Ler_AnaliseSemPreAnaliseLigada_NaoConsultaNada()
    {
        CadastroLivre livre = new(Guid.CreateVersion7(), Guid.CreateVersion7(), BancaQueAvaliaCadastrosDeTeste.Configuracao(_analise));

        (await LerAsync(livre)).Should().BeEmpty();

        await _reader.DidNotReceiveWithAnyArgs().ListarQuemConcluiuAPreAnaliseAsync(default!, default!, default);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ComAReserva_DizAQuemEstaATodaABanca(bool conduz)
    {
        ReservaDoCadastro reserva = ReservaDoCadastro.De([_quem.Pessoa], [_quem]);
        CadastroDaBancaDto livre = new(Guid.CreateVersion7(), "1", null, new("AC", "Ampla concorrência"), new(Guid.CreateVersion7(), 1),
            SituacaoDoCadastroNaBanca.Disponivel.Codigo(), AtribuidaAMim: false, AtribuidaA: null);

        DecisaoDeAcesso decisao = conduz ? new DecisaoPermitida(null!, null!, null!) : new DecisaoNegada(null!, null!, null!);
        CadastroDaBancaDto reservado = ProjecaoDosCadastros.ComAReserva(livre, new(_analise.Id, _quem.Id, decisao, null!), reserva,
            new Dictionary<Guid, string?> { [_quem.Id] = "Pessoa de Teste" });

        (reservado.Reservado, reservado.ReservadoAMim).Should().Be(((bool?)true, (bool?)true));
        reservado.ReservadoA.Should().Equal(new AvaliadorDoCadastroDto(_quem.Id, "Pessoa de Teste"));
    }

    private Task<IReadOnlyDictionary<Guid, ReservaDoCadastro>> LerAsync(params CadastroLivre[] livres) =>
        new ReservaDosCadastros(_reader, _designacoes).LerAsync(_analise.Id, livres, Instante, CancellationToken.None);

    private QuemConcluiuAPreAnalise Conclusao(Guid convocacaoId, Guid bancaId) =>
        new(convocacaoId, bancaId, _quem.Pessoa.Emissor, _quem.Pessoa.ContaId);

    private void Concluidas(params QuemConcluiuAPreAnalise[] conclusoes) =>
        _reader.ListarQuemConcluiuAPreAnaliseAsync(default!, default!, default).ReturnsForAnyArgs(conclusoes);
}
