namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AtribuicaoDosCadastros;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class AssumirCadastroReservadoTests
{
    private readonly BancaDaEtapa _analise = BancaQueAvaliaCadastrosDeTeste.Criar(limite: 2);
    private readonly CenarioDaAssuncaoDeTeste _cenario;
    private readonly DesignacaoNaBanca _quemPreAnalisou;

    public AssumirCadastroReservadoTests()
    {
        _cenario = new(_analise, ConfiguracaoComPreAnaliseLigadaDeTeste.Com(_analise, BancaDePreAnaliseDeTeste.Criar()));
        _quemPreAnalisou = DesignacaoNaBanca.Criar(_analise.Id, new PessoaDaBanca("emissor-de-teste", "quem-pre-analisou"),
            TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, CenarioDaAssuncaoDeTeste.Instante);
        EmExercicio(_cenario.Designacao, _quemPreAnalisou);
    }

    [Fact]
    public async Task Assumir_ReservadoAOutraPessoa_RecusaSemAtribuir()
    {
        ConcluidaPor(_quemPreAnalisou.Pessoa);

        Result<CadastroAssumidoDto> recusada = await _cenario.AssumirAsync();

        recusada.Errors.Select(static erro => erro.Error.Code).Should().Equal(AvaliacaoDaConvocacaoErrorCodes.Reservada);
        _cenario.Avaliacao.DesignacaoId.Should().BeNull();
    }

    [Fact]
    public async Task Assumir_ReservadoAQuemAssume_Assume()
    {
        ConcluidaPor(CenarioDaAssuncaoDeTeste.Pessoa);

        (await _cenario.AssumirAsync()).IsSuccess.Should().BeTrue();

        _cenario.Avaliacao.DesignacaoId.Should().Be(_cenario.Designacao.Id);
    }

    [Fact]
    public async Task Assumir_ReservadoAOutraPessoaENoLimite_RecusaPelosDois()
    {
        ConcluidaPor(_quemPreAnalisou.Pessoa);
        _cenario.ComCadastrosEmAnalise(2);

        Result<CadastroAssumidoDto> recusada = await _cenario.AssumirAsync();

        recusada.Errors.Select(static erro => erro.Error.Code)
            .Should().Equal(AvaliacaoDaConvocacaoErrorCodes.Reservada, AvaliacaoDaConvocacaoErrorCodes.LimiteAtingido);
    }

    [Fact]
    public async Task Assumir_JaAtribuido_NaoConsultaAReserva()
    {
        ConcluidaPor(_quemPreAnalisou.Pessoa);
        _cenario.EntregarAOutraPessoa();

        Result<CadastroAssumidoDto> recusada = await _cenario.AssumirAsync();

        recusada.Errors.Select(static erro => erro.Error.Code).Should().Equal(AvaliacaoDaConvocacaoErrorCodes.JaAtribuida);
        await _cenario.Reader.DidNotReceiveWithAnyArgs().ListarQuemConcluiuAPreAnaliseAsync(default!, default!, default);
    }

    // Regra ainda sem resposta da CGA: hoje a análise não espera a pré-análise terminar para ser assumida.
    [Fact]
    public async Task Assumir_ComAPreAnaliseAindaEmAndamento_Assume()
    {
        (await _cenario.AssumirAsync()).IsSuccess.Should().BeTrue();
    }

    // Regra ainda sem resposta da CGA: hoje o cadastro fica livre enquanto quem pré-analisou é substituído.
    [Fact]
    public async Task Assumir_ComQuemPreAnalisouSubstituido_Assume()
    {
        ConcluidaPor(_quemPreAnalisou.Pessoa);
        EmExercicio(_cenario.Designacao);

        (await _cenario.AssumirAsync()).IsSuccess.Should().BeTrue();
    }

    private void ConcluidaPor(PessoaDaBanca pessoa) =>
        _cenario.Reader.ListarQuemConcluiuAPreAnaliseAsync(default!, default!, default).ReturnsForAnyArgs(chamada =>
            [new QuemConcluiuAPreAnalise(chamada.ArgAt<IReadOnlyCollection<Guid>>(0).Single(),
                chamada.ArgAt<IReadOnlyCollection<Guid>>(1).Single(), pessoa.Emissor, pessoa.ContaId)]);

    private void EmExercicio(params DesignacaoNaBanca[] designacoes) =>
        _cenario.Designacoes.ListarEmExercicioAsync(
            Arg.Is<IReadOnlyCollection<Guid>>(bancas => bancas.SequenceEqual(new[] { _analise.Id })), CenarioDaAssuncaoDeTeste.Instante, Arg.Any<CancellationToken>())
            .Returns(designacoes);
}
