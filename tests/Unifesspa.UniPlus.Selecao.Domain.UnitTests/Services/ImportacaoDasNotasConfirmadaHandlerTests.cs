namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static CenarioDasEntradasDaClassificacao;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes.ProcessosDeTeste;

public sealed class ImportacaoDasNotasConfirmadaHandlerTests
{
    private static readonly string[] Coletados = ["DATA_NASCIMENTO", Fator];
    private static readonly DateTimeOffset ConfirmadaEm = Envio.AddDays(33);
    private static readonly DateTimeOffset Instante = ConfirmadaEm.AddMinutes(1);

    private readonly CenarioDasEntradasDaClassificacao _cenario = new() { OpcoesDeCurso = 1, DivulgaResultado = true };
    private readonly IUnitOfWork _unidade = Substitute.For<IUnitOfWork>();

    public ImportacaoDasNotasConfirmadaHandlerTests()
    {
        _cenario.Retornos.LerAsync(default!, default).ReturnsForAnyArgs(Task.FromResult<IReadOnlyList<EvidenciasDaInscricaoDoInep>>([]));
        _cenario.Conflitos.ListarAsync(default, default, default!, default).ReturnsForAnyArgs(Task.FromResult<IReadOnlyList<ConflitoDoRetornoDoInep>>([]));
        _cenario.Avaliacoes.ListarAsync(default, default!, default).ReturnsForAnyArgs(Task.FromResult(new AvaliacoesDaEtapaLidas([], [])));
    }

    [Fact(DisplayName = "Com tudo certo, grava o cálculo em nome de quem confirmou, no instante do cálculo e sob a trava do processo")]
    public async Task Handle_SemImpedimento_GravaEmNomeDeQuemConfirmou()
    {
        ConfirmacaoDaImportacaoDasNotas confirmacao = Confirmada(_cenario.Publicar(Coletados));

        await ConsumirAsync(confirmacao);

        CalculoDaClassificacao calculo = Gravado();
        (calculo.CalculadoPorConta, calculo.CalculadoPorNome, calculo.CalculadoEm).Should().Be(("conta-de-marlene", "Marlene", Instante));
        await _cenario.Repositorio.Received(1).TravarParaCalcularAClassificacaoAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "A confirmação que deixou de valer não inicia o cálculo")]
    public async Task Handle_ConfirmacaoSemValor_NaoCalcula()
    {
        ConfirmacaoDaImportacaoDasNotas confirmacao = Confirmada(_cenario.Publicar(Coletados));
        _cenario.DadosDaImportacao = _cenario.DadosDaImportacao with { UltimoArquivoRecebidoEm = ConfirmadaEm.AddSeconds(1) };

        await ConsumirAsync(confirmacao);

        NadaCalculado();
    }

    [Fact(DisplayName = "Quando há confirmação mais nova, a mensagem da anterior não calcula em nome de quem a fez")]
    public async Task Handle_ConfirmacaoSubstituida_NaoCalcula()
    {
        Guid versao = _cenario.Publicar(Coletados);
        ConfirmacaoDaImportacaoDasNotas anterior = Confirmada(versao);
        Confirmada(versao);

        await ConsumirAsync(anterior);

        NadaCalculado();
    }

    [Fact(DisplayName = "A mensagem de uma confirmação que não existe não inicia o cálculo")]
    public async Task Handle_ConfirmacaoInexistente_NaoCalcula()
    {
        _cenario.Publicar(Coletados);

        await _cenario.ConsumirAsync(new(_cenario.ProcessoId, Guid.CreateVersion7()), Instante, _unidade);

        NadaCalculado();
    }

    [Fact(DisplayName = "Com o resultado preliminar publicado nada é calculado, ainda que o definitivo não tenha saído")]
    public async Task Handle_PreliminarPublicado_NaoCalcula()
    {
        _cenario.ProdutosDoResultado = [Resultado, ProdutoDaFase.Criar("RESULTADO_CLASSIFICACAO", PapelDaPublicacaoPrevista.Definitivo)];
        ConfirmacaoDaImportacaoDasNotas confirmacao = Confirmada(_cenario.Publicar(Coletados));
        await _cenario.PublicarItemAsync(Resultado);

        await ConsumirAsync(confirmacao);

        NadaCalculado();
    }

    [Fact(DisplayName = "A pendência que impede o cálculo não grava nada e não faz a mensagem ser repetida")]
    public async Task Handle_Pendencia_NaoCalculaENaoLanca()
    {
        Guid versao = _cenario.Publicar(Coletados);
        Guid inscricao = _cenario.Inscrever(versao, OpcoesDeCursoDaInscricao.Reidratar(CursoA, null), new(["AC"], []),
            ("DATA_NASCIMENTO", "2001-02-03"), ("EDICOES_DO_ENEM", new[] { "2025" }));
        _cenario.Retornos.LerAsync(default!, default).ReturnsForAnyArgs(Task.FromResult<IReadOnlyList<EvidenciasDaInscricaoDoInep>>(
            [new(inscricao, [EvidenciaDoRetornoDoInep.ComResultado(2025)])]));

        await ConsumirAsync(Confirmada(versao));

        NadaCalculado();
    }

    [Fact(DisplayName = "A mensagem repetida não grava outro cálculo")]
    public async Task Handle_MensagemRepetida_NaoGravaOutro()
    {
        ConfirmacaoDaImportacaoDasNotas confirmacao = Confirmada(_cenario.Publicar(Coletados));
        await ConsumirAsync(confirmacao);
        CalculoDaClassificacao primeiro = Gravado();
        _cenario.Ultimos.LerAsync(default!, default).ReturnsForAnyArgs(new UltimoCalculoDaClassificacao(primeiro.Id, primeiro.NumeroDoCalculo,
            primeiro.VersaoConfiguracaoId, primeiro.Situacao, primeiro.ResumoDasEntradas, primeiro.ResumoDoResultado, primeiro.CalculadoEm, primeiro.VersaoDoCalculo));

        await ConsumirAsync(confirmacao);

        _cenario.Calculos.Received(1).Adicionar(Arg.Any<CalculoDaClassificacao>());
    }

    [Fact(DisplayName = "A inscrição que muda durante o cálculo interrompe o consumo, para desfazer a transação e repetir a mensagem")]
    public async Task Handle_InscricaoAlterada_Lanca()
    {
        ConfirmacaoDaImportacaoDasNotas confirmacao = Confirmada(_cenario.Publicar(Coletados));
        _unidade.SalvarAlteracoesAsync(default).ThrowsAsyncForAnyArgs(new DbUpdateConcurrencyException());

        Func<Task> consumir = () => ConsumirAsync(confirmacao);

        await consumir.Should().ThrowAsync<InvalidOperationException>();
    }

    private ConfirmacaoDaImportacaoDasNotas Confirmada(Guid versao)
    {
        ConfirmacaoDaImportacaoDasNotas confirmacao = ConfirmacaoDaImportacaoDasNotas.Registrar(_cenario.ProcessoId, EtapaDoEnem.Id,
            new(Guid.CreateVersion7(), versao, Guid.CreateVersion7()), new("conta-de-marlene", "Marlene", ConfirmadaEm), resumoDasEntradas: null);
        _cenario.Confirmacoes.ObterAsync(confirmacao.Id, Arg.Any<CancellationToken>()).Returns(confirmacao);
        _cenario.Confirmacoes.ObterUltimaDaEtapaAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(confirmacao);
        return confirmacao;
    }

    private Task ConsumirAsync(ConfirmacaoDaImportacaoDasNotas confirmacao) =>
        _cenario.ConsumirAsync(new(confirmacao.ProcessoSeletivoId, confirmacao.Id), Instante, _unidade);

    private CalculoDaClassificacao Gravado() =>
        (CalculoDaClassificacao)_cenario.Calculos.ReceivedCalls()
            .Single(static chamada => chamada.GetMethodInfo().Name == nameof(ICalculosDaClassificacaoRepository.Adicionar)).GetArguments()[0]!;

    private void NadaCalculado()
    {
        _cenario.Calculos.DidNotReceive().Adicionar(Arg.Any<CalculoDaClassificacao>());
        _unidade.ReceivedCalls().Should().BeEmpty();
    }
}
