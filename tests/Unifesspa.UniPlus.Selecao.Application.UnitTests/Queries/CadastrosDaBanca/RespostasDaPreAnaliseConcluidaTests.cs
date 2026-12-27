namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CadastrosDaBanca;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static ParecerVigenteNoCadastroAbertoTests;

/// <summary>A resposta de cada item de conferência depois que a pré-análise é concluída e o rascunho dela é apagado.</summary>
public sealed class RespostasDaPreAnaliseConcluidaTests
{
    private static readonly PermissaoSelecao[] DeQuemAvalia = [PermissaoSelecao.AvaliacoesAvaliar, PermissaoSelecao.AvaliacoesConsultar];

    [Fact]
    public async Task Handle_PreAnaliseConcluida_TrazAsRespostasDaConclusaoDosItensQueQuemConcluiuVe()
    {
        CenarioDaConsultaDosCadastros cenario = new(BancaDePreAnaliseDeTeste.Criar(), DeQuemAvalia);
        CadastroRecebido cadastro = Receber(cenario);
        Concluir(cenario, cadastro.Avaliacao);

        CadastroAbertoDto aberto = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!;

        ItemAConferirDto item = aberto.ItensDeConferencia.Should().ContainSingle().Subject;
        (item.Chave, item.Resposta).Should().Be((ItemVisivel, "NAO_ATENDIDO"));
        aberto.RascunhoDaConferencia.Should().BeNull();
    }

    [Fact]
    public async Task Handle_PreAnaliseConcluidaVistaPorQuemSoConduz_TrazAsRespostasDaConclusao()
    {
        CenarioDaConsultaDosCadastros cenario = new(BancaDePreAnaliseDeTeste.Criar(), [.. DeQuemAvalia, PermissaoSelecao.AvaliacoesConduzir]);
        CadastroRecebido cadastro = Receber(cenario);
        Concluir(cenario, cadastro.Avaliacao);
        cenario.Designacao = cenario.Designar(new("emissor-de-teste", "presidencia", "Presidência de teste"));

        CadastroAbertoDto aberto = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!;

        aberto.ItensDeConferencia.Should().ContainSingle().Which.Resposta.Should().Be("NAO_ATENDIDO");
    }

    [Fact]
    public async Task Handle_PreAnaliseNaoConcluida_NaoLeConclusao()
    {
        CenarioDaConsultaDosCadastros cenario = new(BancaDePreAnaliseDeTeste.Criar(), DeQuemAvalia);
        CadastroRecebido cadastro = Receber(cenario);

        CadastroAbertoDto aberto = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!;

        aberto.ItensDeConferencia.Should().ContainSingle().Which.Resposta.Should().BeNull();
        await cenario.Avaliacoes.DidNotReceiveWithAnyArgs().ObterUltimaConclusaoAsync(default, default);
    }

    [Fact]
    public async Task Handle_NaBancaDeAnalise_NaoTrazRespostaNemLeConclusaoDePreAnalise()
    {
        CenarioDaConsultaDosCadastros cenario = new(DeQuemAvalia);
        CadastroRecebido cadastro = Receber(cenario);

        CadastroAbertoDto aberto = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!;

        aberto.ItensDeConferencia.Should().ContainSingle().Which.Resposta.Should().BeNull();
        await cenario.Avaliacoes.DidNotReceiveWithAnyArgs().ObterUltimaConclusaoAsync(default, default);
    }

    private static void Concluir(CenarioDaConsultaDosCadastros cenario, AvaliacaoDaConvocacao avaliacao)
    {
        ConclusaoCifrada cifrada = new(Guid.CreateVersion7(), ConteudoCifradoDasMarcacoes.Reidratar([3]), ParecerPreliminar: null, [], []);
        ConclusaoDaPreAnalise conclusao = avaliacao.ConcluirPreAnalise(
            cenario.Designacao!, cifrada, [Guid.CreateVersion7()], ultima: null, CenarioDaConsultaDosCadastros.Instante).Value!;
        cenario.Avaliacoes.ObterUltimaConclusaoAsync(avaliacao.Id, Arg.Any<CancellationToken>()).Returns(conclusao);
        cenario.Cifrador.DecifrarMarcacoesAsync(conclusao.Id, conclusao.Marcacoes, Arg.Any<CancellationToken>()).Returns(
            new ConteudoDasMarcacoes(conclusao.Id, EscolhaDaListaId: null,
                [new(ItemVisivel, RespostaDaConferencia.NaoAtendido), new(ItemQueNaoApareceMais, RespostaDaConferencia.NaoAtendido)]));
    }
}
