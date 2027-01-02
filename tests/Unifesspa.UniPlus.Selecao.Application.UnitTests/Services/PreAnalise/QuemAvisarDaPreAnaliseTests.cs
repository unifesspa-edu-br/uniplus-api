namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PreAnalise;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

using static CenarioDoAvisoDaPreAnalise;

/// <summary>Quem recebe o aviso da pré-análise sem conclusão.</summary>
public sealed class QuemAvisarDaPreAnaliseTests
{
    private readonly CenarioDoAvisoDaPreAnalise _cenario = new();

    [Fact(DisplayName = "Recebem a presidência, o vice e quem está com o cadastro, cada pessoa uma vez só")]
    public async Task Listar_MaisDeUmMotivo_UmPorPessoa()
    {
        DesignacaoNaBanca presidencia = _cenario.Dirigente("presidencia");
        DesignacaoNaBanca vice = _cenario.Dirigente("vice", FuncaoNaBanca.VicePresidencia);
        DesignacaoNaBanca maria = _cenario.Avaliadora("maria");
        _cenario.Avaliadora("sem-cadastro");

        IReadOnlyList<DestinatarioDaPreAnalise> destinatarios = await ListarAsync(presidencia.Id, vice.Id, maria.Id);

        destinatarios.Select(static d => (d.DesignacaoId, d.Endereco.Valor)).Should().BeEquivalentTo(
        [
            (presidencia.Id, EnderecoDe("presidencia")),
            (vice.Id, EnderecoDe("vice")),
            (maria.Id, EnderecoDe("maria")),
        ]);
    }

    [Fact(DisplayName = "Quem está com o cadastro e saiu da banca, ou está substituído, não recebe")]
    public async Task Listar_ForaDoExercicio_NaoRecebe()
    {
        DesignacaoNaBanca presidencia = _cenario.Dirigente("presidencia");
        DesignacaoNaBanca saiu = _cenario.Designacao("saiu");

        (await ListarAsync(saiu.Id)).Select(static d => d.DesignacaoId).Should().Equal(presidencia.Id);
    }

    [Fact(DisplayName = "Sem e-mail institucional a pessoa não recebe, as demais recebem e o log diz só a banca e a quantidade")]
    public async Task Listar_SemEndereco_RegistraSoABancaEAQuantidade()
    {
        DesignacaoNaBanca presidencia = _cenario.Dirigente("presidencia");
        DesignacaoNaBanca maria = _cenario.Avaliadora("maria");
        _cenario.ContasSemEndereco.Add("presidencia");

        (await ListarAsync(maria.Id)).Select(static d => d.DesignacaoId).Should().Equal(maria.Id);

        _cenario.LogDeQuemAvisar.Registros.Should().ContainSingle().Which.Propriedades.Keys
            .Should().BeEquivalentTo(["BancaId", "Quantidade", "{OriginalFormat}"]);
        _cenario.LogDeQuemAvisar.Registros[0].Mensagem.Should().NotContain("@").And.NotContain(presidencia.Pessoa.ContaId);
    }

    [Fact(DisplayName = "A falha ao ler o e-mail de uma pessoa não impede as demais, e o log não leva o endereço")]
    public async Task Listar_FalhaNoEndereco_SegueComAsDemais()
    {
        _cenario.Dirigente("presidencia");
        DesignacaoNaBanca maria = _cenario.Avaliadora("maria");
        _cenario.ContasComFalhaNoEndereco.Add("presidencia");

        (await ListarAsync(maria.Id)).Select(static d => d.DesignacaoId).Should().Equal(maria.Id);

        _cenario.LogDeQuemAvisar.Registros.Should().ContainSingle().Which.Propriedades["TipoDaFalha"]
            .Should().Be(nameof(InvalidOperationException));
    }

    [Fact(DisplayName = "O cancelamento encerra a leitura sem ser tratado como falha de uma pessoa")]
    public async Task Listar_Cancelado_PropagaOCancelamento()
    {
        _cenario.Dirigente("presidencia");
        _cenario.ContasComFalhaNoEndereco.Add("presidencia");
        using CancellationTokenSource cancelamento = new();
        await cancelamento.CancelAsync();

        Func<Task> listar = () => _cenario.QuemAvisar.ListarAsync(
            _cenario.Banca, Linha(), Fim.AddHours(-1), cancelamento.Token);

        await listar.Should().ThrowAsync<OperationCanceledException>();
        _cenario.LogDeQuemAvisar.Registros.Should().BeEmpty();
    }

    private static PreAnaliseSemConclusao Linha(params Guid[] comCadastro) =>
        new("Banca de pré-análise documental 1", Fim, 2, comCadastro.ToHashSet());

    private Task<IReadOnlyList<DestinatarioDaPreAnalise>> ListarAsync(params Guid[] comCadastro) =>
        _cenario.QuemAvisar.ListarAsync(_cenario.Banca, Linha(comCadastro), Fim.AddHours(-1), CancellationToken.None);
}
