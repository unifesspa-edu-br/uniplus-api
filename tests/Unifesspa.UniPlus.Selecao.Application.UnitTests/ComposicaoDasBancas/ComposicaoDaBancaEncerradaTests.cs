namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.ComposicaoDasBancas;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>A composição da banca encerrada não muda: nem integrantes, nem designações, nem substituições.</summary>
public sealed class ComposicaoDaBancaEncerradaTests
{
    private readonly CenarioDasOperacoesDaComposicao _cenario = new();

    public static TheoryData<string> Operacoes => ["incluir", "retirar", "confirmar", "revogar", "substituir", "antecipar"];

    /// <summary>As operações que a composição do cenário aceita; a confirmação ainda pede a configuração publicada.</summary>
    public static TheoryData<string> OperacoesAceitas => ["incluir", "retirar", "revogar", "substituir", "antecipar"];

    [Theory(DisplayName = "A operação sobre o que existe na banca encerrada é recusada, na fase e na etapa, e nada é gravado")]
    [MemberData(nameof(Operacoes))]
    public async Task Operacao_BancaEncerrada_RecusaSemGravar(string operacao)
    {
        _cenario.Permitir();
        _cenario.EncerrarABanca();
        _cenario.MirarNoQueExiste(operacao, _cenario.ComComposicao(comSubstituicao: operacao == "antecipar"));

        (await _cenario.RecusasAsync(operacao, etapa: null)).Should().Equal(CadastroDaBancaErrorCodes.BancaEncerrada);
        (await _cenario.RecusasAsync(operacao, _cenario.Etapa)).Should().Equal(CadastroDaBancaErrorCodes.BancaEncerrada);

        ConferirQueNadaFoiGravado();
    }

    [Theory(DisplayName = "A mesma operação é aceita enquanto a banca funciona")]
    [MemberData(nameof(OperacoesAceitas))]
    public async Task Operacao_BancaEmFuncionamento_Aceita(string operacao)
    {
        _cenario.Permitir();
        _cenario.MirarNoQueExiste(operacao, _cenario.ComComposicao(comSubstituicao: operacao == "antecipar"));

        (await _cenario.RecusasAsync(operacao, etapa: null)).Should().BeEmpty();

        await _cenario.UnidadeDeTrabalho.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Theory(DisplayName = "O encerramento responde antes da designação ou da substituição que não existe")]
    [MemberData(nameof(Operacoes))]
    public async Task Operacao_BancaEncerradaComAlvoInexistente_RecusaPeloEncerramento(string operacao)
    {
        _cenario.Permitir();
        _cenario.EncerrarABanca();
        _cenario.ComComposicao();

        (await _cenario.RecusasAsync(operacao, etapa: null)).Should().Equal(CadastroDaBancaErrorCodes.BancaEncerrada);

        ConferirQueNadaFoiGravado();
    }

    [Theory(DisplayName = "Sem a permissão de designar, a resposta é o não encontrado, e o cadastro da banca não é lido")]
    [MemberData(nameof(Operacoes))]
    public async Task Operacao_SemPermissao_NaoLeOCadastro(string operacao)
    {
        _cenario.Permitir();
        _cenario.EncerrarABanca();
        _cenario.ComComposicao();
        _cenario.Acesso.ExigirAsync(default!, default!, default).ReturnsForAnyArgs(ResultadoDoAcesso.Negado);
        _cenario.Cadastros.ClearReceivedCalls();
        _cenario.Repositorio.ClearReceivedCalls();

        (await _cenario.RecusasAsync(operacao, etapa: null)).Should().Equal(CenarioDasOperacoesDaComposicao.NaoEncontradoDa(operacao));

        _cenario.Cadastros.ReceivedCalls().Should().BeEmpty();
        _cenario.Repositorio.ReceivedCalls().Should().BeEmpty();
    }

    [Theory(DisplayName = "O encerramento é lido depois de a composição ser aberta com a banca bloqueada")]
    [MemberData(nameof(Operacoes))]
    public async Task Operacao_LeOEncerramentoDepoisDoBloqueio(string operacao)
    {
        _cenario.Permitir();
        _cenario.EncerrarABanca();
        _cenario.ComComposicao();
        List<string> passos = [];
        AnotarOsPassos(passos);

        await _cenario.RecusasAsync(operacao, etapa: null);

        string[] bloqueioDasParalelas = operacao is "confirmar" or "substituir" ? ["bloqueia as bancas da análise"] : [];
        passos.Should().Equal([.. bloqueioDasParalelas, "abre a composição", "lê o encerramento"]);
    }

    private void AnotarOsPassos(List<string> passos)
    {
        _cenario.Repositorio.WhenForAnyArgs(static composicoes => composicoes.TravarParaEncaminharAsync(default, default!, default))
            .Do(_ => passos.Add("bloqueia as bancas da análise"));
        _cenario.Repositorio.WhenForAnyArgs(static composicoes => composicoes.ObterParaAlterarComposicaoEmMontagemAsync(default, default, default, default, default))
            .Do(_ => passos.Add("abre a composição"));
        _cenario.Repositorio.WhenForAnyArgs(static composicoes => composicoes.ObterParaAlterarDesignacoesESubstituicoesAsync(default, default, default, default, default))
            .Do(_ => passos.Add("abre a composição"));
        _cenario.Cadastros.WhenForAnyArgs(static cadastros => cadastros.ListarEncerradasAsync(default, default!, default))
            .Do(_ => passos.Add("lê o encerramento"));
    }

    private void ConferirQueNadaFoiGravado()
    {
        _cenario.UnidadeDeTrabalho.ReceivedCalls().Should().BeEmpty();
        _cenario.Repositorio.DidNotReceiveWithAnyArgs().Adicionar(default!);
        _cenario.Repositorio.DidNotReceiveWithAnyArgs().AdicionarSubstituicao(default!);
        _cenario.Repositorio.DidNotReceiveWithAnyArgs().Remover(default!);
        _ = _cenario.Repositorio.DidNotReceiveWithAnyArgs().GarantirPortariaAsync(default!, default, default);
    }
}
