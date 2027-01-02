namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ConclusaoDaPreAnaliseTests
{
    private static readonly DateTimeOffset Instante = new(2027, 2, 2, 12, 0, 0, TimeSpan.Zero);

    private readonly AvaliacaoDaConvocacao _avaliacao = AvaliacaoDaConvocacao.Do(EncaminhamentoDaConvocacao.Criar(
        new(Guid.CreateVersion7(), NumeroDaChamada.Criar(1).Value!, Guid.CreateVersion7(), Guid.CreateVersion7()),
        new(Guid.CreateVersion7(), Guid.CreateVersion7(), "AC"), Guid.CreateVersion7(), Guid.CreateVersion7(), Instante));

    private readonly DesignacaoNaBanca _designacao = Designacao("avaliadora");

    public ConclusaoDaPreAnaliseTests() => _avaliacao.Assumir(_designacao, Instante);

    [Fact]
    public void Concluir_ComPedido_RegistraQuemConcluiuEDeixaOCadastroConcluido()
    {
        Guid primeiro = Guid.CreateVersion7();
        Guid segundo = Guid.CreateVersion7();

        ConclusaoDaPreAnalise conclusao = Concluir(_designacao, [segundo, primeiro]).Value!;

        (conclusao.AvaliacaoId, conclusao.AtribuicaoId, conclusao.RegistradaPorContaId, conclusao.Numero)
            .Should().Be((_avaliacao.Id, _avaliacao.AtribuicaoVigenteId!.Value, "avaliadora", 1));
        conclusao.ComprovantesConferidos.Should().BeEquivalentTo([primeiro, segundo]);
        conclusao.Pedidos.Should().ContainSingle().Which.ConclusaoId.Should().Be(conclusao.Id);
        Enum.GetValues<SituacaoDoCadastroNaBanca>().Where(situacao => AvaliacaoDaConvocacao.NaSituacao(situacao).Compile()(_avaliacao))
            .Should().Equal(SituacaoDoCadastroNaBanca.Concluida);
    }

    [Fact]
    public void Concluir_CadastroJaConcluido_RecusaDeNovoENaoSeRedistribui()
    {
        Concluir(_designacao, [Guid.CreateVersion7()]);

        Concluir(_designacao, [Guid.CreateVersion7()]).Error!.Code.Should().Be(PreAnaliseErrorCodes.JaConcluida);
        _avaliacao.RecusaParaAtribuir(Designacao("outra"))!.Code.Should().Be(PreAnaliseErrorCodes.JaConcluida);
    }

    [Fact]
    public void RecusaPorEstarConcluido_PreAnaliseConcluidaEReaberta_RecusaApenasEnquantoConcluida()
    {
        ConclusaoDaPreAnalise conclusao = Concluir(_designacao, [Guid.CreateVersion7()]).Value!;

        _avaliacao.RecusaPorEstarConcluido()!.Code.Should().Be(PreAnaliseErrorCodes.JaConcluida);
        _avaliacao.Reabrir(_designacao, conclusao, Instante);
        _avaliacao.RecusaPorEstarConcluido().Should().BeNull();
    }

    [Fact]
    public void Concluir_CadastroDeOutraPessoa_Recusa()
    {
        Concluir(Designacao("outra"), [Guid.CreateVersion7()]).Error!.Code
            .Should().Be(AvaliacaoDaConvocacaoErrorCodes.NaoAtribuidaAVoce);
        _avaliacao.SituacaoDaPreAnalise.Should().BeNull();
    }

    [Fact]
    public void Reabrir_PorQuemConcluiu_VoltaAEmAnaliseENumeraASeguinte()
    {
        ConclusaoDaPreAnalise primeira = Concluir(_designacao, [Guid.CreateVersion7()]).Value!;

        ReaberturaDaPreAnalise reabertura = _avaliacao.Reabrir(_designacao, primeira, Instante).Value!;

        (reabertura.AvaliacaoId, reabertura.ConclusaoId, _avaliacao.SituacaoDaPreAnalise, _avaliacao.Situacao)
            .Should().Be((_avaliacao.Id, primeira.Id, SituacaoDaPreAnalise.Reaberta, SituacaoDoCadastroNaBanca.EmAnalise));
        Concluir(_designacao, [Guid.CreateVersion7()], primeira).Value!.Numero.Should().Be(2);
    }

    [Fact]
    public void Reabrir_SemEstarConcluidaOuPorOutraPessoa_Recusa()
    {
        ConclusaoDaPreAnalise conclusao = Concluir(_designacao, [Guid.CreateVersion7()]).Value!;

        _avaliacao.Reabrir(Designacao("outra"), conclusao, Instante).Error!.Code
            .Should().Be(AvaliacaoDaConvocacaoErrorCodes.NaoAtribuidaAVoce);
        _avaliacao.Reabrir(_designacao, conclusao, Instante);
        _avaliacao.Reabrir(_designacao, conclusao, Instante).Error!.Code.Should().Be(PreAnaliseErrorCodes.NaoConcluida);
    }

    [Fact]
    public void Atribuir_CadastroReaberto_PassaASerTrabalhoComumDeQuemRecebe()
    {
        ConclusaoDaPreAnalise conclusao = Concluir(_designacao, [Guid.CreateVersion7()]).Value!;
        _avaliacao.Reabrir(_designacao, conclusao, Instante);
        DesignacaoNaBanca outra = Designacao("outra");

        _avaliacao.Atribuir(outra, new("emissor-de-teste", "presidencia"), TextoSensivelCifrado.Reidratar(new byte[64]), Instante);

        _avaliacao.SituacaoDaPreAnalise.Should().BeNull();
        Concluir(outra, [Guid.CreateVersion7()], conclusao).Value!.Numero.Should().Be(2);
    }

    [Fact]
    public void DevolverPreAnalise_Concluida_VoltaAEstarSobAnaliseENumeraASeguinte()
    {
        ConclusaoDaPreAnalise conclusao = Concluir(_designacao, [Guid.CreateVersion7()]).Value!;
        Guid devolucaoId = Guid.CreateVersion7();
        TextoSensivelCifrado justificativa = TextoSensivelCifrado.Reidratar(new byte[64]);

        ReaberturaDaPreAnalise devolucao = _avaliacao.DevolverPreAnalise(
            conclusao, new("emissor-de-teste", "presidencia"), (devolucaoId, justificativa), Instante).Value!;

        (devolucao.Id, devolucao.ConclusaoId, devolucao.RegistradaPorContaId, devolucao.Justificativa)
            .Should().Be((devolucaoId, conclusao.Id, "presidencia", justificativa));
        (_avaliacao.SituacaoDaPreAnalise, _avaliacao.DesignacaoId).Should().Be(((SituacaoDaPreAnalise?)null, _designacao.Id));
        Enum.GetValues<SituacaoDoCadastroNaBanca>().Where(situacao => AvaliacaoDaConvocacao.NaSituacao(situacao).Compile()(_avaliacao))
            .Should().Equal(SituacaoDoCadastroNaBanca.EmAnalise);
        Concluir(_designacao, [Guid.CreateVersion7()], conclusao).Value!.Numero.Should().Be(2);
    }

    [Fact]
    public void DevolverPreAnalise_EmAndamentoOuReaberta_Recusa()
    {
        _avaliacao.RecusaPorPreAnaliseNaoConcluida()!.Code.Should().Be(PreAnaliseErrorCodes.NaoConcluida);
        ConclusaoDaPreAnalise conclusao = Concluir(_designacao, [Guid.CreateVersion7()]).Value!;
        _avaliacao.Reabrir(_designacao, conclusao, Instante);

        Result<ReaberturaDaPreAnalise> recusada = _avaliacao.DevolverPreAnalise(conclusao, new("emissor-de-teste", "presidencia"),
            (Guid.CreateVersion7(), TextoSensivelCifrado.Reidratar(new byte[64])), Instante);

        recusada.Error!.Code.Should().Be(PreAnaliseErrorCodes.NaoConcluida);
        _avaliacao.SituacaoDaPreAnalise.Should().Be(SituacaoDaPreAnalise.Reaberta);
    }

    private static DesignacaoNaBanca Designacao(string conta) => DesignacaoNaBanca.Criar(Guid.CreateVersion7(),
        new PessoaDaBanca("emissor-de-teste", conta), TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, Instante);

    private Result<ConclusaoDaPreAnalise> Concluir(
        DesignacaoNaBanca designacao, IReadOnlyCollection<Guid> comprovantes, ConclusaoDaPreAnalise? ultima = null)
    {
        ItemCifradoDoPedido item = new(
            Guid.CreateVersion7(), new(null, "NOME_DA_MAE", null), ConteudoCifradoDoParecer.Reidratar([1]), [1]);
        ConclusaoCifrada cifrada = new(Guid.CreateVersion7(), ConteudoCifradoDasMarcacoes.Reidratar([2]), null,
            [new("HABILITACAO", comprovantes.First(), [item])], []);
        return _avaliacao.ConcluirPreAnalise(designacao, cifrada, comprovantes, ultima, Instante);
    }
}
