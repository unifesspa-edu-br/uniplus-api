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
    public void Concluir_CadastroDeOutraPessoa_Recusa()
    {
        Concluir(Designacao("outra"), [Guid.CreateVersion7()]).Error!.Code
            .Should().Be(AvaliacaoDaConvocacaoErrorCodes.NaoAtribuidaAVoce);
        _avaliacao.SituacaoDaPreAnalise.Should().BeNull();
    }

    private static DesignacaoNaBanca Designacao(string conta) => DesignacaoNaBanca.Criar(Guid.CreateVersion7(),
        new PessoaDaBanca("emissor-de-teste", conta), TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, Instante);

    private Result<ConclusaoDaPreAnalise> Concluir(DesignacaoNaBanca designacao, IReadOnlyCollection<Guid> comprovantes)
    {
        ItemCifradoDoPedido item = new(
            Guid.CreateVersion7(), new(null, "NOME_DA_MAE", null), ConteudoCifradoDoParecer.Reidratar([1]));
        ConclusaoCifrada cifrada = new(Guid.CreateVersion7(), ConteudoCifradoDasMarcacoes.Reidratar([2]), null,
            [new("HABILITACAO", comprovantes.First(), [item])]);
        return _avaliacao.ConcluirPreAnalise(designacao, cifrada, comprovantes, Instante);
    }
}
