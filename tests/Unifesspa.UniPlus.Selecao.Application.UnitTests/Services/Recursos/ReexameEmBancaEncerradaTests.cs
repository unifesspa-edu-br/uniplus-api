namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos.Reexame;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A banca encerrada não conclui o reexame de documento reenviado.</summary>
public sealed class ReexameEmBancaEncerradaTests
{
    private static readonly Guid Processo = Guid.CreateVersion7();
    private static readonly Guid Banca = Guid.CreateVersion7();
    private static readonly PessoaDaBanca Pessoa = new("https://idp.exemplo/realms/unifesspa", "pessoa-ficticia");

    private readonly IDesignacoesDeQuemAvaliaRepository _designacoes = Substitute.For<IDesignacoesDeQuemAvaliaRepository>();
    private readonly ICadastroDaBancaRepository _cadastros = Substitute.For<ICadastroDaBancaRepository>();
    private readonly DateTimeOffset _instante = new(2027, 1, 20, 12, 0, 0, TimeSpan.Zero);

    public ReexameEmBancaEncerradaTests() =>
        _cadastros.ListarEncerradasAsync(default, default!, default).ReturnsForAnyArgs(new HashSet<Guid> { Banca });

    [Fact(DisplayName = "Quem segue designado na banca encerrada recebe só a recusa do encerramento")]
    public async Task BancaEncerrada_Recusa()
    {
        _designacoes.ObterEmExercicioAsync(Banca, Pessoa, _instante, Arg.Any<CancellationToken>())
            .Returns(DesignacaoNaBanca.Criar(Banca, Pessoa, TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, _instante));

        Result<DesignacaoNaBanca> conferido = await ConferirAsync();

        conferido.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(CadastroDaBancaErrors.BancaEncerrada().Code);
    }

    [Fact(DisplayName = "Quem não tem mais a designação não fica sabendo se a banca foi encerrada")]
    public async Task SemDesignacao_NaoLeOEncerramento()
    {
        Result<DesignacaoNaBanca> conferido = await ConferirAsync();

        conferido.Error!.Code.Should().Be(AtoAutorizadoDaBanca.DesignacaoMudou.Code);
        _cadastros.ReceivedCalls().Should().BeEmpty();
    }

    // O que vem depois do encerramento (configuração, inscrição e o que se leu do reexame) não chega a ser consultado.
    private Task<Result<DesignacaoNaBanca>> ConferirAsync()
    {
        DecisoesDeAcessoDeTeste acesso = new DecisoesDeAcessoDeTeste(Pessoa.ContaId, PermissaoSelecao.AvaliacoesAvaliar).DesignadaA(Banca);
        AtoAutorizadoDaBanca ato = new(Guid.CreateVersion7(), new UnidadeDaFase(Guid.CreateVersion7(), DecisoesDeAcessoDeTeste.UnidadeDona),
            Guid.CreateVersion7(), VinculosDaBanca.From(Guid.CreateVersion7(), Banca).Value!);
        ConferenciaDoEstadoParaOReexame conferencia = new(
            new DesignacaoDeQuemAvaliaSobTrava(acesso.Verificador, _designacoes), null!, null!, null!, _cadastros);

        return conferencia.ConferirAsync(
            new ConcluirReexameDoRecursoCommand(Processo, ato, Guid.CreateVersion7(), []), Pessoa, null!, _instante, CancellationToken.None);
    }
}
