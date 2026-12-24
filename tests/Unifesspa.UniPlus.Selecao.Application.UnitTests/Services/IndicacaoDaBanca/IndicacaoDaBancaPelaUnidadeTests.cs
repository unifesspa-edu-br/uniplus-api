namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.IndicacaoDaBanca;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class IndicacaoDaBancaPelaUnidadeTests
{
    private const string Ppi = "LB_PPI";
    private const string Pcd = "LI_PCD";
    private static readonly (string? Campo, string Codigo)[] RecusasDoPedidoComDefeitos =
    [
        ("bancaId", IndicacaoDaBancaErrorCodes.BancaNaoPronta),
        ("convocacaoIds[1]", IndicacaoDaBancaErrorCodes.ConvocacaoDeOutraChamada),
        ("convocacaoIds[3]", IndicacaoDaBancaErrorCodes.JaTemBanca),
        ("convocacaoIds[5]", IndicacaoDaBancaErrorCodes.JaTemBanca),
        ("convocacaoIds[2]", IndicacaoDaBancaErrorCodes.EnvioNaoConcluido),
        ("convocacaoIds[5]", IndicacaoDaBancaErrorCodes.EnvioNaoConcluido),
        ("convocacaoIds[4]", IndicacaoDaBancaErrorCodes.NaoPassaPelaAnalise),
    ];
    private readonly CenarioDaIndicacao _cenario = new();

    [Fact(DisplayName = "A indicação grava cada pessoa na banca escolhida, com a conta de quem indicou, o instante e o cadastro da avaliação")]
    public async Task Indicar_PessoasSemBanca_GravaTodas()
    {
        (BancaDaEtapa a, BancaDaEtapa b) = DuasDocumentais();
        ConvocacaoView[] pessoas = [_cenario.QueEnviou(Ppi), _cenario.QueEnviou(Ppi)];

        Result<BancaIndicadaDto> resultado = await _cenario.IndicarAsync(a.Id, b.Id, [.. pessoas.Select(static p => p.Id)]);

        resultado.Value.Should().Be(new BancaIndicadaDto(2, CenarioDaIndicacao.Agora));
        _cenario.Encaminhamentos.Gravados.Select(static g => (g.ConvocacaoId, g.BancaId, g.PrimeiraBancaDaAnaliseId, g.EncaminhadaPor, g.EncaminhadaEm))
            .Should().Equal(pessoas.Select(p => (p.Id, b.Id, a.Id, (string?)"conta-de-quem-indica", CenarioDaIndicacao.Agora)));
        _cenario.Encaminhamentos.Avaliacoes.Should().HaveCount(2);
        await _cenario.Composicoes.Received(1).TravarParaEncaminharAsync(_cenario.ProcessoId,
            Arg.Is<IReadOnlyCollection<Guid>>(bancas => bancas.SequenceEqual(new[] { a.Id, b.Id })), Arg.Any<CancellationToken>());
        await _cenario.Unidade.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Os defeitos do corpo do pedido voltam juntos, sem consultar chamada, banca nem modo")]
    public async Task Indicar_CorpoVazio_RecusaTudoSemLer()
    {
        DuasDocumentais();

        Result<BancaIndicadaDto> resultado = await _cenario.IndicarAsync(null, null);

        Recusas(resultado).Should().Equal(
            ("analiseId", CodigosDeValidacao.Obrigatorio),
            ("bancaId", CodigosDeValidacao.Obrigatorio),
            ("convocacaoIds", IndicacaoDaBancaErrorCodes.NenhumaInformada));
        await NadaFoiLidoNemGravadoAsync();
    }

    [Fact(DisplayName = "Pessoas demais e repetidas são recusadas juntas, cada repetida na posição dela")]
    public async Task Indicar_AcimaDoLimiteComRepetidas_RecusaJuntas()
    {
        (BancaDaEtapa a, _) = DuasDocumentais();
        Guid[] ids = [.. Enumerable.Range(0, 100).Select(static _ => Guid.CreateVersion7())];

        Result<BancaIndicadaDto> resultado = await _cenario.IndicarAsync(a.Id, a.Id, [.. ids, ids[0], ids[5]]);

        Recusas(resultado).Should().Equal(
            ("convocacaoIds", IndicacaoDaBancaErrorCodes.QuantidadeAcimaDoLimite),
            ("convocacaoIds[100]", IndicacaoDaBancaErrorCodes.Repetida),
            ("convocacaoIds[101]", IndicacaoDaBancaErrorCodes.Repetida));
        await NadaFoiLidoNemGravadoAsync();
    }

    [Fact(DisplayName = "A análise que a versão da chamada não tem interrompe o pedido antes de qualquer bloqueio")]
    public async Task Indicar_AnaliseInexistente_Recusa()
    {
        (BancaDaEtapa a, _) = DuasDocumentais();

        Result<BancaIndicadaDto> resultado = await _cenario.IndicarAsync(Guid.CreateVersion7(), a.Id, Guid.CreateVersion7());

        Recusas(resultado).Should().Equal(("analiseId", IndicacaoDaBancaErrorCodes.AnaliseInexistente));
        await NadaFoiLidoNemGravadoAsync();
    }

    [Fact(DisplayName = "Na análise que o sistema distribui, a recusa diz como passar a indicar e nenhuma pessoa é conferida")]
    public async Task Indicar_ModoAutomatico_Recusa()
    {
        (BancaDaEtapa a, _) = DuasDocumentais();
        _cenario.ComModo(FormaDeEncaminhamento.Automatica);

        Result<BancaIndicadaDto> resultado = await _cenario.IndicarAsync(a.Id, a.Id, Guid.CreateVersion7());

        Recusas(resultado).Should().Equal((null, IndicacaoDaBancaErrorCodes.AnaliseAutomatica));
        await NenhumaPessoaFoiConferidaAsync();
    }

    [Fact(DisplayName = "Com uma só banca na análise em modo manual, a indicação é gravada")]
    public async Task Indicar_UmaSoBancaManual_Grava()
    {
        BancaDaEtapa ppi = Documental("ppi", Ppi);
        _cenario.ComEtapas(CenarioDaIndicacao.Etapa(1, ppi, Documental("pcd", Pcd)));
        ConvocacaoView pessoa = _cenario.QueEnviou(Ppi);

        Result<BancaIndicadaDto> resultado = await _cenario.IndicarAsync(ppi.Id, ppi.Id, pessoa.Id);

        resultado.IsSuccess.Should().BeTrue();
        _cenario.Encaminhamentos.Gravados.Should().ContainSingle().Which.BancaId.Should().Be(ppi.Id);
    }

    [Fact(DisplayName = "Com uma só banca de pré-análise em modo manual, a indicação é gravada")]
    public async Task Indicar_UmaSoBancaDePreAnalise_Grava()
    {
        BancaDaEtapa unica = _cenario.Banca("pre", TipoDeBanca.PreAnaliseDocumental, Ppi);
        _cenario.ComEtapas(BancasDaChamadaDeTeste.PreAnalise(1, new VinculosDaPreAnalise("fase", null, null), unica));
        ConvocacaoView pessoa = _cenario.QueEnviou(Ppi);

        Result<BancaIndicadaDto> resultado = await _cenario.IndicarAsync(unica.Id, unica.Id, pessoa.Id);

        resultado.IsSuccess.Should().BeTrue();
        _cenario.Encaminhamentos.Gravados.Should().ContainSingle().Which.BancaId.Should().Be(unica.Id);
    }

    [Fact(DisplayName = "Com uma só banca na análise em modo automático, a indicação é recusada como a das demais")]
    public async Task Indicar_UmaSoBancaAutomatica_Recusa()
    {
        BancaDaEtapa ppi = Documental("ppi", Ppi);
        _cenario.ComEtapas(CenarioDaIndicacao.Etapa(1, ppi));
        _cenario.ComModo(FormaDeEncaminhamento.Automatica);

        Result<BancaIndicadaDto> resultado = await _cenario.IndicarAsync(ppi.Id, ppi.Id, _cenario.QueEnviou(Ppi).Id);

        Recusas(resultado).Should().Equal((null, IndicacaoDaBancaErrorCodes.AnaliseAutomatica));
        await NenhumaPessoaFoiConferidaAsync();
    }

    [Fact(DisplayName = "A banca única que não está pronta continua recusada")]
    public async Task Indicar_UmaSoBancaNaoPronta_Recusa()
    {
        BancaDaEtapa ppi = Documental("ppi", Ppi);
        _cenario.ComEtapas(CenarioDaIndicacao.Etapa(1, ppi));
        _cenario.SemComposicao(ppi);

        Result<BancaIndicadaDto> resultado = await _cenario.IndicarAsync(ppi.Id, ppi.Id, _cenario.QueEnviou(Ppi).Id);

        Recusas(resultado).Should().Equal(("bancaId", IndicacaoDaBancaErrorCodes.BancaNaoPronta));
        _cenario.Encaminhamentos.Gravados.Should().BeEmpty();
    }

    [Fact(DisplayName = "A banca que a unidade cadastrou recebe quem ela indicar, na análise da banca de origem")]
    public async Task Indicar_BancaCadastrada_Grava()
    {
        BancaDaEtapa ppi = Documental("ppi", Ppi);
        _cenario.ComEtapas(CenarioDaIndicacao.Etapa(1, ppi));
        Guid cadastrada = _cenario.Cadastrar(ppi);

        Result<BancaIndicadaDto> resultado = await _cenario.IndicarAsync(ppi.Id, cadastrada, _cenario.QueEnviou(Ppi).Id);

        resultado.IsSuccess.Should().BeTrue();
        _cenario.Encaminhamentos.Gravados.Select(static g => (g.BancaId, g.PrimeiraBancaDaAnaliseId)).Should().Equal((cadastrada, ppi.Id));
    }

    [Theory(DisplayName = "A banca encerrada é recusada pelo encerramento, tenha ou não a composição, junto com as recusas das pessoas")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Indicar_BancaEncerrada_RecusaComAsDemais(bool completa)
    {
        (BancaDaEtapa a, BancaDaEtapa b) = DuasDocumentais(Documental("pcd_a", Pcd), Documental("pcd_b", Pcd));
        Guid[] pedido = PedidoComDefeitos(a);
        _cenario.Encerrar(b.Id);
        if (!completa) _cenario.SemComposicao(b);

        Result<BancaIndicadaDto> resultado = await _cenario.IndicarAsync(a.Id, b.Id, pedido);

        Recusas(resultado).Should().Equal([("bancaId", IndicacaoDaBancaErrorCodes.BancaEncerrada), .. RecusasDoPedidoComDefeitos.Skip(1)]);
        await _cenario.Unidade.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact(DisplayName = "O encerramento é lido depois da trava das bancas da análise")]
    public async Task Indicar_LeOEncerramentoDepoisDaTrava()
    {
        (BancaDaEtapa a, _) = DuasDocumentais();

        await _cenario.IndicarAsync(a.Id, a.Id, _cenario.QueEnviou(Ppi).Id);

        Received.InOrder(() =>
        {
            _ = _cenario.Composicoes.TravarParaEncaminharAsync(_cenario.ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
            _ = _cenario.Cadastros.ListarEncerradasAsync(_cenario.ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
        });
    }

    [Fact(DisplayName = "As recusas da banca e das pessoas voltam juntas, por motivo e depois por posição, e ninguém é gravado")]
    public async Task Indicar_VariosDefeitos_RecusaNaOrdem()
    {
        (BancaDaEtapa a, BancaDaEtapa b) = DuasDocumentais(Documental("pcd_a", Pcd), Documental("pcd_b", Pcd));
        Guid[] pedido = PedidoComDefeitos(a);
        _cenario.SemComposicao(b);

        Result<BancaIndicadaDto> resultado = await _cenario.IndicarAsync(a.Id, b.Id, pedido);

        Recusas(resultado).Should().Equal(RecusasDoPedidoComDefeitos);
        _cenario.Encaminhamentos.Gravados.Should().HaveCount(2);
        await _cenario.Unidade.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact(DisplayName = "A banca de outra análise dispensa conferir se ela está completa")]
    public async Task Indicar_BancaDeOutraAnalise_NaoConfereAComposicao()
    {
        BancaDaEtapa daOutra = Documental("pcd_a", Pcd);
        (BancaDaEtapa a, _) = DuasDocumentais(daOutra, Documental("pcd_b", Pcd));

        Result<BancaIndicadaDto> resultado = await _cenario.IndicarAsync(a.Id, daOutra.Id, _cenario.QueEnviou(Ppi).Id);

        Recusas(resultado).Should().Equal(("bancaId", IndicacaoDaBancaErrorCodes.BancaDeOutraAnalise));
        await _cenario.Composicoes.DidNotReceiveWithAnyArgs().ListarParaLeituraAsync(default, default, default, default!, default);
    }

    [Fact(DisplayName = "A pessoa que a condição da etapa deixa de fora não passa pela análise")]
    public async Task Indicar_ForaDoPublicoDaEtapa_Recusa()
    {
        BancaDaEtapa a = Documental("a", Ppi, Pcd);
        BancaDaEtapa b = Documental("b", Ppi, Pcd);
        _cenario.ComEtapas(CenarioDaIndicacao.EtapaDe(1, BancasDaChamadaDeTeste.Convocado(Ppi), a, b));

        Result<BancaIndicadaDto> resultado = await _cenario.IndicarAsync(a.Id, a.Id, _cenario.QueEnviou(Pcd).Id);

        Recusas(resultado).Should().Equal(("convocacaoIds[0]", IndicacaoDaBancaErrorCodes.NaoPassaPelaAnalise));
    }

    [Fact(DisplayName = "Quem tem um dado faltando na inscrição é recusado com esse motivo, depois de quem não passa, e ninguém é gravado")]
    public async Task Indicar_DadoAusente_Recusa()
    {
        BancaDaEtapa a = Documental("a", Ppi);
        _cenario.ComEtapas(_cenario.EtapaPorCorOuRaca(1, a));
        Guid[] pedido = [.. new[] { "PARDA", null, "BRANCA" }.Select(cor => _cenario.QueRespondeu(Ppi, cor).Id)];

        Result<BancaIndicadaDto> resultado = await _cenario.IndicarAsync(a.Id, a.Id, pedido);

        Recusas(resultado).Should().Equal(
            ("convocacaoIds[2]", IndicacaoDaBancaErrorCodes.NaoPassaPelaAnalise),
            ("convocacaoIds[1]", IndicacaoDaBancaErrorCodes.DadoAusenteNaInscricao));
        _cenario.Encaminhamentos.Gravados.Should().BeEmpty();
    }

    [Fact(DisplayName = "As respostas das pessoas do pedido são lidas de uma vez, e não uma a uma")]
    public async Task Indicar_PublicoPorResposta_LeAsRespostasDeUmaVez()
    {
        BancaDaEtapa a = Documental("a", Ppi);
        _cenario.ComEtapas(_cenario.EtapaPorCorOuRaca(1, a));
        Guid[] pedido = [.. Enumerable.Range(0, 5).Select(_ => _cenario.QueRespondeu(Ppi, "PARDA").Id)];

        Result<BancaIndicadaDto> resultado = await _cenario.IndicarAsync(a.Id, a.Id, pedido);

        resultado.Value!.Quantidade.Should().Be(5);
        await _cenario.Dados.Respostas.ReceivedWithAnyArgs(1).LerAsync(default!, default!, default);
    }

    /// <summary>
    /// Em ordem: quem pode ser indicado, quem é de outra chamada, quem não enviou, quem já tem banca, quem a análise não atende e
    /// quem tem banca sem ter enviado.
    /// </summary>
    private Guid[] PedidoComDefeitos(BancaDaEtapa banca)
    {
        ConvocacaoView comBanca = _cenario.QueEnviou(Ppi);
        GravarSemIndicacao(banca, comBanca);
        ConvocacaoView comBancaESemEnvio = _cenario.Convocada(Ppi);
        GravarSemIndicacao(banca, comBancaESemEnvio);
        return
        [
            _cenario.QueEnviou(Ppi).Id, Guid.CreateVersion7(), _cenario.Convocada(Ppi).Id, comBanca.Id, _cenario.QueEnviou(Pcd).Id,
            comBancaESemEnvio.Id,
        ];
    }

    // Grava direto: a indicação não encaminha quem não concluiu o envio.
    private void GravarSemIndicacao(BancaDaEtapa banca, ConvocacaoView convocacao)
    {
        EncaminhamentoDaConvocacao encaminhamento = EncaminhamentoDaConvocacao.Criar(
            new(convocacao.ChamadaId, NumeroDaChamada.Criar(1).Value!, convocacao.ProcessoSeletivoId, convocacao.VersaoConfiguracaoId),
            new(convocacao.Id, convocacao.InscricaoId, Ppi), banca.Id, banca.Id, CenarioDaIndicacao.Agora);
        _cenario.Encaminhamentos.Adicionar(encaminhamento, AvaliacaoDaConvocacao.Do(encaminhamento));
    }

    private static IEnumerable<(string? Campo, string Codigo)> Recusas(Result<BancaIndicadaDto> resultado) =>
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code));

    private async Task NadaFoiLidoNemGravadoAsync()
    {
        await _cenario.Composicoes.DidNotReceiveWithAnyArgs().TravarParaEncaminharAsync(default, default!, default);
        await _cenario.Formas.DidNotReceiveWithAnyArgs().ObterEmVigorAsync(default, default!, default);
        await NenhumaPessoaFoiConferidaAsync();
    }

    private async Task NenhumaPessoaFoiConferidaAsync()
    {
        await _cenario.Convocacoes.DidNotReceiveWithAnyArgs().DaChamadaAsync(default, default);
        await _cenario.Unidade.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    private BancaDaEtapa Documental(string chave, params string[] modalidades) =>
        _cenario.Banca(chave, TipoDeBanca.AnaliseDocumental, modalidades);

    private (BancaDaEtapa Primeira, BancaDaEtapa Segunda) DuasDocumentais(params BancaDaEtapa[] outras)
    {
        BancaDaEtapa a = Documental("a", Ppi);
        BancaDaEtapa b = Documental("b", Ppi);
        _cenario.ComEtapas(CenarioDaIndicacao.Etapa(1, [a, b, .. outras]));
        return (a, b);
    }
}
