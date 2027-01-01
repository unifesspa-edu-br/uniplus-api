namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.EncaminhamentoAsBancas;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class EncaminhamentoDaConvocacaoAsBancasTests
{
    private const string Ppi = "LB_PPI";
    private const string Pcd = "LI_PCD";
    private readonly CenarioDoEncaminhamento _cenario = new();

    [Fact(DisplayName = "Quem conclui o envio vai a uma banca de cada análise, com a chamada, a versão e a modalidade da convocação")]
    public async Task Encaminhar_EnvioConcluido_GravaUmaBancaPorAnalise()
    {
        BancaDaEtapa documental = _cenario.Banca("documental", TipoDeBanca.AnaliseDocumental, Ppi);
        BancaDaEtapa entrevista = _cenario.Banca("entrevista", TipoDeBanca.Entrevista, Ppi);
        _cenario.ComEtapas(CenarioDoEncaminhamento.Etapa(1, documental), CenarioDoEncaminhamento.Etapa(2, entrevista));
        ConvocacaoView convocacao = _cenario.QueEnviou(Ppi);

        ResultadoDoEncaminhamento resultado = await _cenario.EncaminharAsync(convocacao);

        resultado.Should().Be(new ResultadoDoEncaminhamento(2, 0, 0, 0));
        _cenario.QueReceberam.Should().Equal(documental.Id, entrevista.Id);
        _cenario.Encaminhamentos.Gravados.Should().AllSatisfy(gravado => DeveSerDa(convocacao, gravado));
        _cenario.Encaminhamentos.Avaliacoes.Select(static avaliacao => avaliacao.EncaminhamentoId)
            .Should().Equal(_cenario.Encaminhamentos.Gravados.Select(static gravado => gravado.Id));
    }

    private static void DeveSerDa(ConvocacaoView convocacao, EncaminhamentoDaConvocacao gravado)
    {
        gravado.ConvocacaoId.Should().Be(convocacao.Id);
        gravado.InscricaoId.Should().Be(convocacao.InscricaoId);
        gravado.ChamadaId.Should().Be(convocacao.ChamadaId);
        gravado.VersaoConfiguracaoId.Should().Be(convocacao.VersaoConfiguracaoId);
        gravado.ModalidadeDeOrigemCodigo.Should().Be(Ppi);
        gravado.EncaminhadaEm.Should().Be(CenarioDoEncaminhamento.Agora);
        gravado.EncaminhadaPor.Should().BeNull();
    }

    [Fact(DisplayName = "Cada pessoa vai à banca da modalidade dela que recebeu menos pessoas, mesmo com chegadas de outra modalidade no meio")]
    public async Task Encaminhar_ModalidadesMisturadas_VaiAQueRecebeuMenos()
    {
        BancaDaEtapa a = _cenario.Banca("a", TipoDeBanca.Heteroidentificacao, Ppi);
        BancaDaEtapa b = _cenario.Banca("b", TipoDeBanca.Heteroidentificacao, Ppi);
        BancaDaEtapa c = _cenario.Banca("c", TipoDeBanca.Heteroidentificacao, Pcd);
        _cenario.ComEtapas(CenarioDoEncaminhamento.Etapa(1, a, b, c));

        foreach (string modalidade in new[] { Pcd, Ppi, Pcd, Ppi, Pcd, Ppi }) await _cenario.EncaminharAsync(_cenario.QueEnviou(modalidade));

        _cenario.QueReceberam.Should().Equal(c.Id, a.Id, c.Id, b.Id, c.Id, a.Id);
        _cenario.Encaminhamentos.Gravados.Select(static gravado => gravado.PrimeiraBancaDaAnaliseId).Should().Equal(c.Id, a.Id, c.Id, a.Id, c.Id, a.Id);
    }

    [Fact(DisplayName = "A banca que a unidade cadastra depois do primeiro envio passa a receber pela mesma alternância")]
    public async Task Encaminhar_BancaCadastradaNoMeio_PassaAReceber()
    {
        BancaDaEtapa a = _cenario.Banca("a", TipoDeBanca.Heteroidentificacao, Ppi);
        _cenario.ComEtapas(CenarioDoEncaminhamento.Etapa(1, a));
        await _cenario.EncaminharAsync(_cenario.QueEnviou(Ppi));

        Guid cadastrada = _cenario.Cadastrar(a);
        foreach (string modalidade in new[] { Ppi, Ppi }) await _cenario.EncaminharAsync(_cenario.QueEnviou(modalidade));

        _cenario.QueReceberam.Should().Equal(a.Id, cadastrada, a.Id);
        _cenario.Encaminhamentos.Gravados.Should().OnlyContain(gravado => gravado.PrimeiraBancaDaAnaliseId == a.Id);
    }

    [Fact(DisplayName = "A banca encerrada não recebe ninguém, e as demais continuam se revezando")]
    public async Task Encaminhar_BancaEncerrada_NaoRecebe()
    {
        BancaDaEtapa a = _cenario.Banca("a", TipoDeBanca.Heteroidentificacao, Ppi);
        BancaDaEtapa b = _cenario.Banca("b", TipoDeBanca.Heteroidentificacao, Ppi);
        _cenario.ComEtapas(CenarioDoEncaminhamento.Etapa(1, a, b));
        Guid cadastrada = _cenario.Cadastrar(a);
        _cenario.Encerrar(b.Id);

        foreach (string modalidade in new[] { Ppi, Ppi, Ppi }) await _cenario.EncaminharAsync(_cenario.QueEnviou(modalidade));

        _cenario.QueReceberam.Should().Equal(a.Id, cadastrada, a.Id);
    }

    [Fact(DisplayName = "Com todas as bancas encerradas, a pessoa fica sem banca e nada é gravado")]
    public async Task Encaminhar_TodasEncerradas_FicaSemBanca()
    {
        BancaDaEtapa a = _cenario.Banca("a", TipoDeBanca.Heteroidentificacao, Ppi);
        _cenario.ComEtapas(CenarioDoEncaminhamento.Etapa(1, a));
        _cenario.Encerrar(a.Id);

        await _cenario.EncaminharAsync(_cenario.QueEnviou(Ppi));

        _cenario.QueReceberam.Should().BeEmpty();
    }

    [Fact(DisplayName = "O encerramento é lido depois da trava das bancas, inclusive da cadastrada")]
    public async Task Encaminhar_LeOEncerramentoDepoisDaTrava()
    {
        BancaDaEtapa a = _cenario.Banca("a", TipoDeBanca.Heteroidentificacao, Ppi);
        _cenario.ComEtapas(CenarioDoEncaminhamento.Etapa(1, a));
        Guid cadastrada = _cenario.Cadastrar(a);

        await _cenario.EncaminharAsync(_cenario.QueEnviou(Ppi));

        Received.InOrder(() =>
        {
            _ = _cenario.Composicoes.TravarParaEncaminharAsync(_cenario.ProcessoId,
                Arg.Is<IReadOnlyCollection<Guid>>(bancas => bancas.Contains(a.Id) && bancas.Contains(cadastrada)), Arg.Any<CancellationToken>());
            _ = _cenario.Cadastros.ListarEncerradasAsync(_cenario.ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
        });
    }

    [Fact(DisplayName = "Com duas bancas documentais de modalidades diferentes, cada pessoa vai só à da modalidade dela e não fica devendo a outra")]
    public async Task Encaminhar_DuasDocumentaisDeModalidadesDiferentes_CadaPessoaVaiSoASua()
    {
        BancaDaEtapa ppi = _cenario.Banca("documental_ppi", TipoDeBanca.AnaliseDocumental, Ppi);
        BancaDaEtapa pcd = _cenario.Banca("documental_pcd", TipoDeBanca.AnaliseDocumental, Pcd);
        _cenario.ComEtapas(CenarioDoEncaminhamento.Etapa(1, ppi, pcd));
        ConvocacaoView[] convocadas = [_cenario.QueEnviou(Ppi), _cenario.QueEnviou(Pcd)];

        foreach (ConvocacaoView convocacao in convocadas)
        {
            (await _cenario.EncaminharAsync(convocacao)).Should().Be(new ResultadoDoEncaminhamento(1, 0, 0, 0));
            (await _cenario.EncaminharAsync(convocacao)).Should().Be(new ResultadoDoEncaminhamento(0, 0, 0, 0), "a análise da outra modalidade não é dela");
        }

        _cenario.QueReceberam.Should().Equal(ppi.Id, pcd.Id);
    }

    [Fact(DisplayName = "Bancas com as mesmas duas modalidades dividem por igual todas as pessoas delas")]
    public async Task Encaminhar_MesmasDuasModalidades_DividemPorIgual()
    {
        BancaDaEtapa a = _cenario.Banca("a", TipoDeBanca.Heteroidentificacao, Ppi, Pcd);
        BancaDaEtapa b = _cenario.Banca("b", TipoDeBanca.Heteroidentificacao, Ppi, Pcd);
        _cenario.ComEtapas(CenarioDoEncaminhamento.Etapa(1, a, b));

        foreach (string modalidade in new[] { Ppi, Pcd, Pcd, Ppi }) await _cenario.EncaminharAsync(_cenario.QueEnviou(modalidade));

        _cenario.QueReceberam.Should().Equal(a.Id, b.Id, a.Id, b.Id);
    }

    [Fact(DisplayName = "A banca que fica pronta depois recebe as próximas pessoas até igualar a outra")]
    public async Task Encaminhar_SegundaBancaProntaDepois_RecebeAteIgualar()
    {
        BancaDaEtapa a = _cenario.Banca("a", TipoDeBanca.Heteroidentificacao, Ppi);
        BancaDaEtapa b = _cenario.Banca("b", TipoDeBanca.Heteroidentificacao, Ppi);
        _cenario.ComEtapas(CenarioDoEncaminhamento.Etapa(1, a, b)).SemComposicao(b);

        for (int pessoa = 0; pessoa < 2; pessoa++) await _cenario.EncaminharAsync(_cenario.QueEnviou(Ppi));
        _cenario.ComComposicao(b);
        for (int pessoa = 0; pessoa < 4; pessoa++) await _cenario.EncaminharAsync(_cenario.QueEnviou(Ppi));

        _cenario.QueReceberam.Should().Equal(a.Id, a.Id, b.Id, b.Id, a.Id, b.Id);
    }

    [Fact(DisplayName = "Sem banca pronta, só essa análise espera; quando a banca fica pronta, o mesmo pedido a completa")]
    public async Task Encaminhar_SemBancaPronta_EsperaECompletaDepois()
    {
        BancaDaEtapa documental = _cenario.Banca("documental", TipoDeBanca.AnaliseDocumental, Ppi);
        BancaDaEtapa entrevista = _cenario.Banca("entrevista", TipoDeBanca.Entrevista, Ppi);
        _cenario.ComEtapas(CenarioDoEncaminhamento.Etapa(1, documental), CenarioDoEncaminhamento.Etapa(2, entrevista)).SemComposicao(documental);
        ConvocacaoView convocacao = _cenario.QueEnviou(Ppi);

        (await _cenario.EncaminharAsync(convocacao)).Should().Be(new ResultadoDoEncaminhamento(1, 1, 0, 0));
        _cenario.ComComposicao(documental);
        (await _cenario.EncaminharAsync(convocacao)).Should().Be(new ResultadoDoEncaminhamento(1, 0, 0, 0));

        _cenario.QueReceberam.Should().Equal(entrevista.Id, documental.Id);
    }

    [Fact(DisplayName = "Repetir o pedido não gera outro encaminhamento nem trava banca")]
    public async Task Encaminhar_JaEncaminhada_NaoRepete()
    {
        _cenario.ComEtapas(CenarioDoEncaminhamento.Etapa(1, _cenario.Banca("a", TipoDeBanca.Entrevista, Ppi)));
        ConvocacaoView convocacao = _cenario.QueEnviou(Ppi);
        await _cenario.EncaminharAsync(convocacao);
        _cenario.Composicoes.ClearReceivedCalls();

        (await _cenario.EncaminharAsync(convocacao)).Encaminhadas.Should().Be(0);

        _cenario.Encaminhamentos.Gravados.Should().ContainSingle();
        await NaoTravouAsync();
    }

    [Fact(DisplayName = "O pedido repetido que esperou a trava encontra o encaminhamento já feito e não grava outro")]
    public async Task Encaminhar_EncaminhadaDuranteAEspera_NaoRepete()
    {
        _cenario.ComEtapas(CenarioDoEncaminhamento.Etapa(1, _cenario.Banca("a", TipoDeBanca.Entrevista, Ppi)));
        ConvocacaoView convocacao = _cenario.QueEnviou(Ppi);
        EncaminhamentoDaConvocacaoAsBancas servico = _cenario.Servico();
        _cenario.Composicoes.TravarParaEncaminharAsync(_cenario.ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(_ => _cenario.EncaminharAsync(convocacao), static _ => Task.CompletedTask);

        ResultadoDoEncaminhamento resultado = await servico.EncaminharAsync(convocacao, CancellationToken.None);

        resultado.Should().Be(new ResultadoDoEncaminhamento(0, 0, 0, 0));
        _cenario.Encaminhamentos.Gravados.Should().ContainSingle();
    }

    [Theory(DisplayName = "O rascunho e o envio feito para outra convocação não encaminham")]
    [InlineData(SituacaoDoPreenchimento.Rascunho, true)]
    [InlineData(SituacaoDoPreenchimento.Enviado, false)]
    public async Task Encaminhar_EnvioNaoConcluidoNesta_NaoEncaminha(SituacaoDoPreenchimento situacao, bool nestaConvocacao)
    {
        _cenario.ComEtapas(CenarioDoEncaminhamento.Etapa(1, _cenario.Banca("a", TipoDeBanca.Entrevista, Ppi)));
        ConvocacaoView convocacao = _cenario.Convocada(Ppi);
        _cenario.Preencheu(convocacao, nestaConvocacao ? convocacao.Id : Guid.CreateVersion7(), situacao);

        (await _cenario.EncaminharAsync(convocacao)).Should().Be(new ResultadoDoEncaminhamento(0, 0, 0, 0));

        _cenario.Encaminhamentos.Gravados.Should().BeEmpty();
        await NaoTravouAsync();
    }

    [Fact(DisplayName = "A análise em que a unidade indica a banca não distribui ninguém, mesmo com uma só banca, e as outras análises seguem")]
    public async Task Encaminhar_ModoManual_EsperaAIndicacao()
    {
        BancaDaEtapa unica = _cenario.Banca("unica", TipoDeBanca.Heteroidentificacao, Ppi);
        BancaDaEtapa entrevista = _cenario.Banca("entrevista", TipoDeBanca.Entrevista, Ppi);
        _cenario.ComEtapas(CenarioDoEncaminhamento.Etapa(1, unica), CenarioDoEncaminhamento.Etapa(2, entrevista)).NoManual(unica);
        ConvocacaoView convocacao = _cenario.QueEnviou(Ppi);

        (await _cenario.EncaminharAsync(convocacao)).Should().Be(new ResultadoDoEncaminhamento(1, 0, 0, 0));
        (await _cenario.Servico().TemParaOndeIrAsync(convocacao, [], CancellationToken.None)).Should().BeFalse();

        _cenario.QueReceberam.Should().Equal(entrevista.Id);
    }

    [Theory(DisplayName = "O modo que a unidade define enquanto o encaminhamento espera a trava já vale para ele")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Encaminhar_ModoDefinidoDuranteAEspera_SegueONovo(bool passaAAutomatico)
    {
        BancaDaEtapa banca = _cenario.Banca("a", TipoDeBanca.Entrevista, Ppi);
        _cenario.ComEtapas(CenarioDoEncaminhamento.Etapa(1, banca));
        if (passaAAutomatico) _cenario.NoManual(banca);
        _cenario.Composicoes.TravarParaEncaminharAsync(_cenario.ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask).AndDoes(_ => Definir(banca, passaAAutomatico));

        (await _cenario.EncaminharAsync(_cenario.QueEnviou(Ppi))).Encaminhadas.Should().Be(passaAAutomatico ? 1 : 0);
    }

    private void Definir(BancaDaEtapa banca, bool automatico)
    {
        if (automatico) _cenario.NoAutomatico(banca);
        else _cenario.NoManual(banca);
    }

    [Fact(DisplayName = "A análise sem banca para a modalidade e a etapa indeterminada são contadas à parte e não impedem as demais")]
    public async Task Encaminhar_SemBancaPrevistaOuIndeterminada_ContaAParte()
    {
        BancaDaEtapa entrevista = _cenario.Banca("entrevista", TipoDeBanca.Entrevista, Ppi);
        _cenario.ComEtapas(
            CenarioDoEncaminhamento.Etapa(1, _cenario.Banca("so_pcd", TipoDeBanca.Heteroidentificacao, Pcd)),
            CenarioDoEncaminhamento.EtapaDe(2, ExibicaoDeTeste.Quando(CenarioDosDadosAnalisados.Deficiencia, Operador.Igual, "FISICA"),
                _cenario.Banca("documental", TipoDeBanca.AnaliseDocumental, Ppi)),
            CenarioDoEncaminhamento.EtapaDe(3, BancasDaChamadaDeTeste.Convocado(Pcd), _cenario.Banca("so_de_pcd", TipoDeBanca.Entrevista, Pcd)),
            CenarioDoEncaminhamento.Etapa(4, entrevista));

        (await _cenario.EncaminharAsync(_cenario.QueEnviou(Ppi))).Should().Be(new ResultadoDoEncaminhamento(1, 0, 1, 1));

        _cenario.QueReceberam.Should().Equal(entrevista.Id);
    }

    [Theory(DisplayName = "O intervalo e a página da conferência dos pendentes têm mínimo")]
    [InlineData(9, 1, false)]
    [InlineData(10, 0, false)]
    [InlineData(10, 1, true)]
    public void Opcoes_ConfereOIntervaloEAPagina(int segundos, int pagina, bool validas) =>
        new EncaminhamentoAsBancasOptions { Intervalo = TimeSpan.FromSeconds(segundos), TamanhoDaPagina = pagina }
            .Validas.Should().Be(validas);

    private Task NaoTravouAsync() => _cenario.Composicoes.DidNotReceive()
        .TravarParaEncaminharAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
}
