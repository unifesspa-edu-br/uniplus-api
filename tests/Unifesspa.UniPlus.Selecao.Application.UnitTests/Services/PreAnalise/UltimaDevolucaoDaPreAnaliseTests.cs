namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PreAnalise;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Quem lê o motivo da devolução de uma pré-análise, e até quando. Dados fictícios.</summary>
public sealed class UltimaDevolucaoDaPreAnaliseTests
{
    private const string Motivo = "O pedido de reenvio precisa ser revisto.";

    private static readonly DateTimeOffset Instante = CenarioDoParecerDeTeste.Instante;

    private readonly BancaDaEtapa _banca = BancaDePreAnaliseDeTeste.Criar();
    private readonly CenarioDoParecerDeTeste _cenario;

    public UltimaDevolucaoDaPreAnaliseTests() => _cenario = new(_banca);

    [Fact]
    public async Task Ler_PreAnaliseDevolvida_MostraOMotivoAQuemEstaComOCadastro()
    {
        Devolver(Concluir());

        AnaliseLida lida = await LerAsync(_cenario.Designacao.Id);

        lida.UltimaDevolucao.Should().Be(new UltimaDevolucaoDto(Instante, Motivo));
    }

    [Fact]
    public async Task Ler_PreAnaliseDevolvida_NaoMostraNemDecifraParaQuemNaoEstaComOCadastro()
    {
        Devolver(Concluir());

        AnaliseLida lida = await LerAsync(Guid.CreateVersion7());

        lida.UltimaDevolucao.Should().BeNull();
        await _cenario.Cifrador.DidNotReceiveWithAnyArgs().DecifrarDevolucaoAsync(default, default!, default);
    }

    [Fact]
    public async Task Ler_ReaberturaPelaPropriaPessoa_NaoTemMotivo()
    {
        ReaberturaDaPreAnalise propria = _cenario.Avaliacao.Reabrir(_cenario.Designacao, Concluir(), Instante).Value!;
        Reaberta(propria);

        (await LerAsync(_cenario.Designacao.Id)).UltimaDevolucao.Should().BeNull();
    }

    [Fact]
    public async Task Ler_PreAnaliseNuncaConcluida_NaoMostraDevolucao() =>
        (await LerAsync(_cenario.Designacao.Id)).UltimaDevolucao.Should().BeNull();

    private ConclusaoDaPreAnalise Concluir()
    {
        ConclusaoCifrada cifrada = new(Guid.CreateVersion7(), ConteudoCifradoDasMarcacoes.Reidratar([2]), null, [], []);
        return _cenario.Avaliacao
            .ConcluirPreAnalise(_cenario.Designacao, cifrada, [_cenario.ComprovanteId], null, Instante).Value!;
    }

    private void Reaberta(ReaberturaDaPreAnalise reabertura) => _cenario.Avaliacoes
        .ObterReaberturaDaUltimaConclusaoAsync(_cenario.Avaliacao.Id, Arg.Any<CancellationToken>()).Returns(reabertura);

    private void Devolver(ConclusaoDaPreAnalise conclusao)
    {
        Guid devolucaoId = Guid.CreateVersion7();
        ReaberturaDaPreAnalise devolucao = _cenario.Avaliacao.DevolverPreAnalise(conclusao,
            new("emissor-de-teste", "presidencia"), (devolucaoId, TextoSensivelCifrado.Reidratar([1])), Instante).Value!;
        Reaberta(devolucao);
        _cenario.Cifrador.DecifrarDevolucaoAsync(devolucao.Id, devolucao.Justificativa!, Arg.Any<CancellationToken>())
            .Returns(new ConteudoDaDevolucao(devolucao.Id, TextoSensivel.Criar(Motivo)));
    }

    // Só o que a leitura da devolução usa: quem lê, o cadastro e o fato de a banca ser de pré-análise.
    private async Task<AnaliseLida> LerAsync(Guid designacaoId)
    {
        ConteudoDoCadastro conteudo = _cenario.Lido().Conteudo with { PreAnalise = new(_banca, []) };
        LeitorDosCadastros leitor = new(_banca.Id, designacaoId, new DecisaoPermitida(null!, null!, null!), Decisao: null!);
        LeituraDaAnaliseDoCadastro leitura = new(_cenario.Avaliacoes, _cenario.Cifrador, _cenario.Designacoes, itens: null!);
        return (await leitura.LerAsync(new(leitor, _cenario.Avaliacao, null!, conteudo), CancellationToken.None)).Value!;
    }
}
