namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static CenarioDasEntradasDaClassificacao;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes.ProcessosDeTeste;

/// <summary>O que se lê para dizer a situação: quando uma confirmação espera o cálculo e quando deixa de esperar.</summary>
public sealed class SituacaoDoCalculoDoItemTests
{
    private static readonly string[] Coletados = ["DATA_NASCIMENTO", Fator];
    private static readonly DateTimeOffset ConfirmadaEm = Envio.AddDays(33);
    private static readonly DateTimeOffset LogoDepois = ConfirmadaEm.AddMinutes(1);
    private static readonly string Resumo = new('c', 64);

    private readonly CenarioDasEntradasDaClassificacao _cenario = new() { OpcoesDeCurso = 1, DivulgaResultado = true };

    public SituacaoDoCalculoDoItemTests()
    {
        _cenario.Retornos.LerAsync(default!, default).ReturnsForAnyArgs(Task.FromResult<IReadOnlyList<EvidenciasDaInscricaoDoInep>>([]));
        _cenario.Conflitos.ListarAsync(default, default, default!, default).ReturnsForAnyArgs(Task.FromResult<IReadOnlyList<ConflitoDoRetornoDoInep>>([]));
        _cenario.Avaliacoes.ListarAsync(default, default!, default).ReturnsForAnyArgs(Task.FromResult(new AvaliacoesDaEtapaLidas([], [])));
    }

    [Fact(DisplayName = "Antes da confirmação o cálculo está impedido pela falta dela")]
    public async Task SemConfirmacao()
    {
        _cenario.Publicar(Coletados);

        SituacaoDecidida decidida = await _cenario.SituarAsync(Resultado.Id, LogoDepois);

        decidida.Situacao.Should().Be(SituacaoDaClassificacaoDoItem.CalculoImpedido);
        decidida.Causas!.Select(static causa => causa.Code).Should().Equal(CalculoDaClassificacaoErrorCodes.ImportacaoDasNotasNaoConfirmada);
    }

    [Theory(DisplayName = "Confirmada e sem o cálculo dela, fica em andamento e, aos cinco minutos, não concluída")]
    [InlineData(1, SituacaoDaClassificacaoDoItem.EmAndamento)]
    [InlineData(5, SituacaoDaClassificacaoDoItem.NaoConcluida)]
    public async Task ConfirmacaoAEspera(int minutos, SituacaoDaClassificacaoDoItem esperada)
    {
        Confirmar(_cenario.Publicar(Coletados), Resumo);

        SituacaoDecidida decidida = await _cenario.SituarAsync(Resultado.Id, ConfirmadaEm.AddMinutes(minutos));

        decidida.Should().BeEquivalentTo(new { Situacao = esperada, CalculoId = (Guid?)null, Desatualizado = (bool?)null });
        decidida.Causas.Should().BeEmpty();
    }

    [Fact(DisplayName = "A confirmação feita com algo impedindo o cálculo não espera por ele")]
    public async Task SemResumo_NaoEspera()
    {
        Confirmar(_cenario.Publicar(Coletados), resumo: null);

        (await _cenario.SituarAsync(Resultado.Id, LogoDepois)).Situacao.Should().Be(SituacaoDaClassificacaoDoItem.NaoCalculada);
    }

    [Fact(DisplayName = "A confirmação de versão anterior do edital não espera cálculo")]
    public async Task VersaoAnterior_NaoEspera()
    {
        Confirmar(_cenario.Publicar(Coletados), Resumo);
        _cenario.Publicar(Coletados);

        (await _cenario.SituarAsync(Resultado.Id, LogoDepois)).Situacao.Should().Be(SituacaoDaClassificacaoDoItem.NaoCalculada);
    }

    [Fact(DisplayName = "A confirmação que deixou de valer é falta de confirmação, e não cálculo em andamento")]
    public async Task ConfirmacaoSemValor()
    {
        Confirmar(_cenario.Publicar(Coletados), Resumo);
        _cenario.DadosDaImportacao = _cenario.DadosDaImportacao with { UltimoArquivoRecebidoEm = ConfirmadaEm.AddSeconds(1) };

        (await _cenario.SituarAsync(Resultado.Id, LogoDepois)).Situacao.Should().Be(SituacaoDaClassificacaoDoItem.CalculoImpedido);
    }

    [Fact(DisplayName = "Só o item do primeiro resultado espera o cálculo da confirmação")]
    public async Task OutroItem_NaoEspera()
    {
        ProdutoDaFase definitivo = ProdutoDaFase.Criar("RESULTADO_CLASSIFICACAO", PapelDaPublicacaoPrevista.Definitivo);
        _cenario.ProdutosDoResultado = [Resultado, definitivo];
        Confirmar(_cenario.Publicar(Coletados), Resumo);

        (await _cenario.SituarAsync(definitivo.Id, LogoDepois)).Situacao.Should().Be(SituacaoDaClassificacaoDoItem.NaoCalculada);
    }

    [Fact(DisplayName = "Voltar aos dados de um cálculo antigo e confirmar espera o cálculo, porque só o último conta")]
    public async Task VoltarADadosJaCalculados_Espera()
    {
        // A banca calculou com uma linha do retorno, trocou para outra, calculou, voltou à primeira e confirmou.
        Guid versao = _cenario.Publicar(Coletados);
        Calculado(versao);
        Confirmar(versao, Resumo);

        (await _cenario.SituarAsync(Resultado.Id, LogoDepois)).Situacao.Should().Be(SituacaoDaClassificacaoDoItem.EmAndamento);
    }

    [Theory(DisplayName = "O cálculo gravado no instante da confirmação ou depois dela encerra a espera, mesmo com outros dados")]
    [InlineData(0)]
    [InlineData(1)]
    public async Task CalculoDesdeAConfirmacao_NaoEspera(int segundos)
    {
        Guid versao = _cenario.Publicar(Coletados);
        Confirmar(versao, Resumo);
        Calculado(versao, calculadoEm: ConfirmadaEm.AddSeconds(segundos));

        SituacaoDecidida decidida = await _cenario.SituarAsync(Resultado.Id, ConfirmadaEm.AddMinutes(10));

        (decidida.Situacao, decidida.Motivo).Should().Be((SituacaoDaClassificacaoDoItem.Calculada, MotivoDaDesatualizacaoDoCalculo.DadosAlterados));
    }

    [Fact(DisplayName = "O cálculo anterior com os mesmos dados da confirmação também encerra a espera")]
    public async Task CalculoAnteriorComOsMesmosDados_NaoEspera()
    {
        Guid versao = _cenario.Publicar(Coletados);
        Confirmar(versao, Resumo);
        Calculado(versao, resumo: Resumo);

        (await _cenario.SituarAsync(Resultado.Id, ConfirmadaEm.AddMinutes(10))).Situacao.Should().Be(SituacaoDaClassificacaoDoItem.Calculada);
    }

    [Fact(DisplayName = "Com o resultado já publicado, a confirmação não espera cálculo")]
    public async Task ResultadoPublicado_NaoEspera()
    {
        Confirmar(_cenario.Publicar(Coletados), Resumo);
        await _cenario.PublicarItemAsync(Resultado);

        (await _cenario.SituarAsync(Resultado.Id, LogoDepois)).Situacao.Should().Be(SituacaoDaClassificacaoDoItem.NaoCalculada);
    }

    [Fact(DisplayName = "Com o edital retificado e a confirmação nova à espera, as inscrições são relidas e o motivo continua sendo a retificação")]
    public async Task RetificadoComConfirmacaoAEspera()
    {
        Guid anterior = _cenario.Publicar(Coletados);
        Guid vigente = _cenario.Publicar(Coletados);
        UltimoCalculoDaClassificacao ultimo = Calculado(anterior);
        Confirmar(vigente, Resumo);

        SituacaoDecidida decidida = await _cenario.SituarAsync(Resultado.Id, LogoDepois);

        (decidida.Situacao, decidida.CalculoId, decidida.Motivo).Should().Be(
            (SituacaoDaClassificacaoDoItem.EmAndamento, ultimo.Id, MotivoDaDesatualizacaoDoCalculo.EditalRetificado));
        decidida.Causas.Should().BeEmpty();
        await _cenario.Participantes.Received(1).LerAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Com o edital retificado e sem confirmação à espera, responde sem reler as inscrições")]
    public async Task RetificadoSemConfirmacaoAEspera()
    {
        Guid anterior = _cenario.Publicar(Coletados);
        _cenario.Publicar(Coletados);
        Calculado(anterior);

        SituacaoDecidida decidida = await _cenario.SituarAsync(Resultado.Id, LogoDepois);

        (decidida.Situacao, decidida.Motivo).Should().Be((SituacaoDaClassificacaoDoItem.Calculada, MotivoDaDesatualizacaoDoCalculo.EditalRetificado));
        decidida.Causas.Should().BeNull();
        await _cenario.Participantes.DidNotReceive().LerAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    private void Confirmar(Guid versao, string? resumo)
    {
        ConfirmacaoDaImportacaoDasNotas confirmacao = ConfirmacaoDaImportacaoDasNotas.Registrar(_cenario.ProcessoId, EtapaDoEnem.Id,
            new(Guid.CreateVersion7(), versao, Guid.CreateVersion7()), new("conta-de-marlene", "Marlene", ConfirmadaEm), resumo);
        _cenario.Confirmacoes.ObterUltimaDaEtapaAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(confirmacao);
    }

    private UltimoCalculoDaClassificacao Calculado(Guid versao, string? resumo = null, DateTimeOffset? calculadoEm = null)
    {
        UltimoCalculoDaClassificacao ultimo = new(Guid.CreateVersion7(), 1, versao, SituacaoDoCalculo.Concluido,
            resumo ?? new string('a', 64), new string('b', 64), calculadoEm ?? ConfirmadaEm.AddDays(-1), VersaoDoCalculoDaClassificacao.Atual);
        _cenario.Ultimos.LerAsync(default!, default).ReturnsForAnyArgs(ultimo);
        return ultimo;
    }
}
