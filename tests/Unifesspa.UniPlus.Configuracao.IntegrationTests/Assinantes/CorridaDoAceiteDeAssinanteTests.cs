namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Assinantes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Assinantes;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Corridas reais, contra Postgres, entre o aceite do convite e as ações da gestão sobre o mesmo cadastro: quem grava
/// primeiro vence, quem leu a versão antiga recebe o conflito de versão da linha, e o cancelamento do aviso feito na
/// transação perdedora não fica gravado (ADR-0119).
/// </summary>
[Collection(ConfiguracaoDbCollection.Name)]
public sealed class CorridaDoAceiteDeAssinanteTests : IAsyncLifetime
{
    private readonly BancoDeAssinantes _banco;

    public CorridaDoAceiteDeAssinanteTests(ConfiguracaoDbFixture fixture)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        _banco = new BancoDeAssinantes(fixture);
    }

    public Task InitializeAsync() => _banco.LimparAsync();

    public Task DisposeAsync() => _banco.LimparAsync();

    [Fact(DisplayName = "O aceite grava primeiro: a transferência que leu a versão antiga recebe o conflito e nada dela fica gravado")]
    public async Task AceiteVence_TransferenciaRecebeOConflito()
    {
        AssinanteDto pessoa = await _banco.CadastrarAsync();
        Guid avisoOriginal = await _banco.PedidoDoAvisoAsync(pessoa.Id);
        ConfirmarAceiteDeAssinanteCommand aceite = await _banco.ComandoDeAceiteAsync(pessoa.Id);

        (DesfechoDaOperacao vencedor, DesfechoDaOperacao perdedor) = await CorrerAsync(
            (repositorio, convite, contexto) => AceitarAsync(aceite, repositorio, convite, contexto),
            (repositorio, convite, contexto) => TransferirAsync(pessoa, repositorio, convite, contexto));

        vencedor.Gravou.Should().BeTrue();
        perdedor.Conflito.Should().NotBeNull();
        (await _banco.ContaEUnidadeAsync(pessoa.Id)).Should().Be((BancoDeAssinantes.Conta, _banco.Origem.Id));
        (await _banco.SituacaoDoPedidoAsync(avisoOriginal)).Should().Be(SituacaoDoPedidoDeEmail.Cancelado);
        (await _banco.QuantidadeDePedidosAsync()).Should().Be(1);
    }

    [Fact(DisplayName = "A transferência grava primeiro: o aceite que leu a versão antiga recebe o conflito e a conta não é vinculada")]
    public async Task TransferenciaVence_AceiteRecebeOConflito()
    {
        AssinanteDto pessoa = await _banco.CadastrarAsync();
        Guid avisoOriginal = await _banco.PedidoDoAvisoAsync(pessoa.Id);
        ConfirmarAceiteDeAssinanteCommand aceite = await _banco.ComandoDeAceiteAsync(pessoa.Id);

        (DesfechoDaOperacao vencedor, DesfechoDaOperacao perdedor) = await CorrerAsync(
            (repositorio, convite, contexto) => TransferirAsync(pessoa, repositorio, convite, contexto),
            (repositorio, convite, contexto) => AceitarAsync(aceite, repositorio, convite, contexto));

        vencedor.Gravou.Should().BeTrue();
        perdedor.Conflito.Should().NotBeNull();
        (await _banco.ContaEUnidadeAsync(pessoa.Id)).Should().Be(((string?)null, _banco.Destino.Id));
        (await _banco.SituacaoDoPedidoAsync(avisoOriginal)).Should().Be(SituacaoDoPedidoDeEmail.Cancelado);
        (await _banco.QuantidadeDePedidosAsync()).Should().Be(2);
    }

    [Fact(DisplayName = "A remoção grava primeiro: o aceite que leu a versão antiga recebe o conflito e a conta não é vinculada")]
    public async Task RemocaoVence_AceiteRecebeOConflito()
    {
        AssinanteDto pessoa = await _banco.CadastrarAsync();
        ConfirmarAceiteDeAssinanteCommand aceite = await _banco.ComandoDeAceiteAsync(pessoa.Id);

        (DesfechoDaOperacao vencedor, DesfechoDaOperacao perdedor) = await CorrerAsync(
            (repositorio, convite, contexto) => RemoverAsync(pessoa, repositorio, convite, contexto),
            (repositorio, convite, contexto) => AceitarAsync(aceite, repositorio, convite, contexto));

        vencedor.Gravou.Should().BeTrue();
        perdedor.Conflito.Should().NotBeNull();
        (await _banco.ContaEUnidadeAsync(pessoa.Id)).Conta.Should().BeNull();
    }

    [Fact(DisplayName = "A transferência que perde a corrida cancelou o aviso na própria transação, e o cancelamento não fica gravado")]
    public async Task TransferenciaPerdedora_CancelamentoDoAvisoNaoFicaGravado()
    {
        AssinanteDto pessoa = await _banco.CadastrarAsync();
        Guid avisoOriginal = await _banco.PedidoDoAvisoAsync(pessoa.Id);

        (DesfechoDaOperacao vencedor, DesfechoDaOperacao perdedor) = await CorrerAsync(
            (repositorio, _, contexto) => AlterarNomeAsync(pessoa.Id, repositorio, contexto),
            (repositorio, convite, contexto) => TransferirAsync(pessoa, repositorio, convite, contexto));

        vencedor.Gravou.Should().BeTrue();
        perdedor.Conflito.Should().NotBeNull();
        (await _banco.SituacaoDoPedidoAsync(avisoOriginal)).Should().Be(SituacaoDoPedidoDeEmail.Pendente);
        (await _banco.QuantidadeDePedidosAsync()).Should().Be(1);
        (await _banco.ContaEUnidadeAsync(pessoa.Id)).UnidadeId.Should().Be(_banco.Origem.Id);
    }

    // O perdedor lê o cadastro e espera; o vencedor só começa depois dessa leitura e termina antes de o perdedor seguir.
    private async Task<(DesfechoDaOperacao Vencedor, DesfechoDaOperacao Perdedor)> CorrerAsync(OperacaoDeAssinantes vencedor, OperacaoDeAssinantes perdedor)
    {
        TaskCompletionSource perdedorLeu = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource vencedorConcluiu = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<DesfechoDaOperacao> tarefaDoPerdedor = _banco.ExecutarAsync(
            perdedor, repositorio => new RepositorioQueEsperaOVencedor(repositorio, perdedorLeu, vencedorConcluiu.Task));
        await Task.WhenAny(perdedorLeu.Task, tarefaDoPerdedor).WaitAsync(TimeSpan.FromSeconds(60));
        perdedorLeu.Task.IsCompleted.Should().BeTrue("o perdedor precisa ler o cadastro antes de o vencedor começar");

        DesfechoDaOperacao desfechoDoVencedor = await ExecutarLiberandoOPerdedorAsync(vencedor, vencedorConcluiu);

        return (desfechoDoVencedor, await tarefaDoPerdedor.WaitAsync(TimeSpan.FromSeconds(60)));
    }

    private async Task<DesfechoDaOperacao> ExecutarLiberandoOPerdedorAsync(OperacaoDeAssinantes vencedor, TaskCompletionSource vencedorConcluiu)
    {
        try
        {
            return await _banco.ExecutarAsync(vencedor).WaitAsync(TimeSpan.FromSeconds(60));
        }
        finally
        {
            vencedorConcluiu.TrySetResult();
        }
    }

    private static async Task<bool> AceitarAsync(
        ConfirmarAceiteDeAssinanteCommand comando, IRepositorioDosAssinantes repositorio, ConviteDeAceiteDoAssinante convite, IUnitOfWork unidade) =>
        (await ConfirmarAceiteDeAssinanteCommandHandler.Handle(comando, repositorio, convite, unidade, TimeProvider.System, CancellationToken.None)).IsSuccess;

    private async Task<bool> TransferirAsync(
        AssinanteDto pessoa, IRepositorioDosAssinantes repositorio, ConviteDeAceiteDoAssinante convite, IUnitOfWork unidade)
    {
        (Result<AssinanteDto> resposta, _) = await TransferirAssinanteCommandHandler.Handle(
            new(_banco.Origem.Id, pessoa.Id, new(FormaDoIfMatch.Informada, pessoa.VersaoDoCadastro), _banco.Destino.Id), repositorio, convite, unidade, CancellationToken.None);
        return resposta.IsSuccess;
    }

    private async Task<bool> RemoverAsync(
        AssinanteDto pessoa, IRepositorioDosAssinantes repositorio, ConviteDeAceiteDoAssinante convite, IUnitOfWork unidade) =>
        (await RemoverAssinanteCommandHandler.Handle(
            new(_banco.Origem.Id, pessoa.Id, new(FormaDoIfMatch.Informada, pessoa.VersaoDoCadastro)), repositorio, convite, unidade, CancellationToken.None)).IsSuccess;

    private async Task<bool> AlterarNomeAsync(Guid id, IRepositorioDosAssinantes repositorio, UniPlusDbContext contexto)
    {
        PessoaCadastradaParaAssinar pessoa = (await repositorio.ObterPorIdNaUnidadeAsync(id, _banco.Origem.Id, CancellationToken.None))
            ?? throw new InvalidOperationException("Cadastro de teste não encontrado.");
        pessoa.AlterarNomeOuContatos("Fulana de Tal Souza", null, null).IsSuccess.Should().BeTrue();
        await repositorio.AtualizarAsync(pessoa, CancellationToken.None);
        await contexto.SalvarAlteracoesAsync();
        return true;
    }
}
