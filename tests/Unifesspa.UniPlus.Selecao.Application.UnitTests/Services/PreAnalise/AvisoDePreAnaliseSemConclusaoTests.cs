namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PreAnalise;

using System.Globalization;
using System.Net;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.PreAnalise;
using Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using static CenarioDoAvisoDaPreAnalise;

/// <summary>Quando o aviso sai, a quem, com que texto e com que identificador (UNI-REQ-0625).</summary>
public sealed class AvisoDePreAnaliseSemConclusaoTests
{
    private const string Finalidade = "selecao.pre-analise-sem-conclusao";

    private readonly CenarioDoAvisoDaPreAnalise _cenario = new();
    private readonly DesignacaoNaBanca _maria;

    public AvisoDePreAnaliseSemConclusaoTests() => _maria = _cenario.Avaliadora("maria");

    [Theory(DisplayName = "O e-mail diz a quantidade, a banca, o processo, o fim do prazo e o que fazer, sem dado de pessoa candidata")]
    [InlineData(null, "Banca de pré-análise documental 1")]
    [InlineData("do campus de Marabá", "banca do campus de Marabá")]
    public async Task Montar_PreAnaliseSemConclusao_TextoCompleto(string? nomeDado, string banca)
    {
        _cenario.Processos.ListarBancasNoCadastroDaUnidadeAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>())
            .Returns([new BancaNoCadastroDaUnidade(_cenario.PreAnalise.Id, null, nomeDado)]);
        _cenario.NovoCadastro(_maria);
        _cenario.NovoCadastro(_maria);

        EnviarEmail email = (await MontarAsync(horasAteOFim: 47)).Should().ContainSingle().Which;

        string texto = $"Há 2 cadastro(s) com a pré-análise em andamento na {banca}, "
            + "no processo Processo Seletivo de Teste 2027. Enquanto ela não for concluída, a pessoa candidata não pode enviar de novo. "
            + "O prazo termina em 10/02/2027 às 20:59 (horário de Brasília). Conclua a pré-análise. "
            + "Se alguém não puder continuar, a presidência ou o vice da banca pode passar o cadastro a outra pessoa.";
        string html = $"<p>{texto.Replace(banca, WebUtility.HtmlEncode(banca), StringComparison.Ordinal)}</p>";
        email.Should().Be(new EnviarEmail(Identificador("48", _maria), EnderecoDe("maria"),
            "Pré-análise sem conclusão, prazo termina em 10/02/2027 às 20:59 (horário de Brasília)", texto, html, Finalidade));
    }

    [Theory(DisplayName = "Só com inscrição cancelada ou com a banca encerrada, nenhum e-mail sai, nem para a presidência")]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Montar_NadaACobrar_NaoEnvia(bool cancelada, bool encerrada)
    {
        _cenario.Dirigente("presidencia");
        Guid inscricao = _cenario.NovoCadastro(_maria).InscricaoId;
        if (cancelada)
        {
            _cenario.InscricoesCanceladas.Add(inscricao);
        }

        if (encerrada)
        {
            _cenario.BancasEncerradas.Add(_cenario.PreAnalise.Id);
        }

        (await MontarAsync(horasAteOFim: 47)).Should().BeEmpty();
    }

    [Fact(DisplayName = "O cadastro de quem saiu da banca conta no texto, e essa pessoa não recebe")]
    public async Task Montar_CadastroDeQuemSaiu_ContaEQuemSaiuNaoRecebe()
    {
        _cenario.NovoCadastro(_maria);
        _cenario.NovoCadastro(_cenario.Designacao("saiu"));

        EnviarEmail email = (await MontarAsync(horasAteOFim: 47)).Should().ContainSingle().Which;

        email.Destinatario.Should().Be(EnderecoDe("maria"));
        email.CorpoTexto.Should().StartWith("Há 2 cadastro(s) ");
    }

    [Theory(DisplayName = "Acima de 24 e até 48 horas sai o aviso de 48; até 24 horas, só o de 24; depois do fim, nenhum")]
    [InlineData((48 * 3600) + 1, null)]
    [InlineData(48 * 3600, "48")]
    [InlineData((47 * 3600) + 1800, "48")]
    [InlineData((24 * 3600) + 1, "48")]
    [InlineData(24 * 3600, "24")]
    [InlineData(3600, "24")]
    [InlineData(0, "24")]
    [InlineData(-1, null)]
    public async Task Montar_Momento_UmSoPorInstante(int segundosAteOFim, string? momento)
    {
        _cenario.NovoCadastro(_maria);

        IReadOnlyList<EnviarEmail> emails = await _cenario.Aviso(Fim.AddSeconds(-segundosAteOFim)).MontarAsync(CancellationToken.None);

        emails.Select(static email => email.MensagemId).Should()
            .Equal(momento is null ? [] : [Identificador(momento, _maria)]);
    }

    [Fact(DisplayName = "As antecedências são as das opções, e não 48 e 24 horas fixas")]
    public async Task Montar_OutrasAntecedencias_ValemAsDasOpcoes()
    {
        _cenario.NovoCadastro(_maria);
        (_cenario.Opcoes.PrimeiraAntecedencia, _cenario.Opcoes.SegundaAntecedencia) = (TimeSpan.FromHours(72), TimeSpan.FromHours(12));

        (await MontarAsync(horasAteOFim: 60)).Select(static email => email.MensagemId).Should().Equal(Identificador("72", _maria));
        (await MontarAsync(horasAteOFim: 20)).Select(static email => email.MensagemId).Should().Equal(Identificador("72", _maria));
        (await MontarAsync(horasAteOFim: 12)).Select(static email => email.MensagemId).Should().Equal(Identificador("12", _maria));
    }

    [Fact(DisplayName = "A rotina registra os pedidos montados e devolve as entregas dos que são novos")]
    public async Task Handle_ComAviso_RegistraOsPedidos()
    {
        _cenario.NovoCadastro(_maria);
        IRegistroDePedidosDeEmail registro = Substitute.For<IRegistroDePedidosDeEmail>();
        EntregarEmail entrega = new(Identificador("24", _maria), Finalidade);
        registro.RegistrarAsync(Arg.Any<IReadOnlyList<EnviarEmail>>(), Arg.Any<CancellationToken>()).Returns([entrega]);

        (Result<int> resposta, IEnumerable<object> mensagens) = await AvisarAsync(registro, horasAteOFim: 10);

        (resposta.Value, mensagens.Single()).Should().Be((1, entrega));
        await registro.Received(1).RegistrarAsync(
            Arg.Is<IReadOnlyList<EnviarEmail>>(emails => emails.Single().MensagemId == entrega.Referencia), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Sem aviso a dar, a rotina não pede registro")]
    public async Task Handle_SemAviso_NaoRegistra()
    {
        IRegistroDePedidosDeEmail registro = Substitute.For<IRegistroDePedidosDeEmail>();

        (Result<int> resposta, IEnumerable<object> mensagens) = await AvisarAsync(registro, horasAteOFim: 10);

        resposta.Value.Should().Be(0);
        mensagens.Should().BeEmpty();
        await registro.DidNotReceiveWithAnyArgs().RegistrarAsync(default!, default);
    }

    [Fact(DisplayName = "Outra execução no mesmo momento, mesmo com outra quantidade, repete o identificador")]
    public async Task Montar_ExecutadoDeNovo_MesmoIdentificador()
    {
        _cenario.NovoCadastro(_maria);
        IReadOnlyList<EnviarEmail> primeira = await MontarAsync(horasAteOFim: 47);
        _cenario.NovoCadastro(_maria);

        (await MontarAsync(horasAteOFim: 30)).Select(static email => email.MensagemId)
            .Should().Equal(primeira.Select(static email => email.MensagemId));
    }

    [Fact(DisplayName = "Com o prazo prorrogado, os dois momentos recomeçam para o novo fim")]
    public async Task Montar_Prorrogado_IdentificadorNovo()
    {
        _cenario.Publicar(permite: false, new FormularioPedidoDeTeste(Documentos, Fim));
        _cenario.NovoCadastro(_maria);
        _cenario.Retificar(new FormularioPedidoDeTeste(Documentos, Fim.AddDays(3)));

        (await MontarAsync(horasAteOFim: 1)).Should().BeEmpty();
        DateTimeOffset novoFim = Fim.AddDays(3);
        (await _cenario.Aviso(novoFim.AddHours(-47)).MontarAsync(CancellationToken.None)).Select(static email => email.MensagemId)
            .Should().Equal(Identificador("48", _maria, novoFim));
    }

    [Fact(DisplayName = "Formulários com fins diferentes geram um aviso por fim para cada pessoa")]
    public async Task Montar_FinsDiferentes_UmPorFim()
    {
        _cenario.Publicar(permite: false,
            new FormularioPedidoDeTeste(Documentos, Fim), new FormularioPedidoDeTeste(Renda, Fim.AddHours(-2)));
        _cenario.NovoCadastro(_maria, Documentos, Renda);

        (await MontarAsync(horasAteOFim: 25)).Select(static email => email.MensagemId).Should().BeEquivalentTo(
            [Identificador("24", _maria, Fim.AddHours(-2)), Identificador("48", _maria)]);
    }

    [Fact(DisplayName = "O cadastro passado a outra pessoa a avisa no momento atual")]
    public async Task Montar_CadastroPassado_AvisaQuemRecebeu()
    {
        CadastroNaBanca cadastro = _cenario.NovoCadastro(_maria);
        DesignacaoNaBanca joao = _cenario.Avaliadora("joao");
        Passar(cadastro, joao);

        (await MontarAsync(horasAteOFim: 10)).Select(static email => (email.MensagemId, email.Destinatario))
            .Should().Equal((Identificador("24", joao), EnderecoDe("joao")));
    }

    [Fact(DisplayName = "Banca sem cadastro pendente não gera e-mail")]
    public async Task Montar_SemCadastro_NenhumEmail()
    {
        _cenario.Dirigente("presidencia");

        (await MontarAsync(horasAteOFim: 10)).Should().BeEmpty();
    }

    [Fact(DisplayName = "A falha numa banca não impede o aviso das demais, e o log leva só a banca, a chamada e o tipo")]
    public async Task Montar_FalhaNumaBanca_SegueComAsDemais()
    {
        _cenario.NovoCadastro(_maria);
        BancaNaChamada comFalha = new(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7());
        _cenario.Chamadas.DoProcessoAsync(comFalha.ProcessoSeletivoId, Arg.Any<CancellationToken>())
            .Returns<Task<IReadOnlyList<Ingresso.Contracts.ChamadaPublicadaView>>>(_ => throw new InvalidOperationException("detalhe"));
        _cenario.Avaliacoes.ListarBancasEChamadasComCadastroEmAnaliseAsync(Arg.Any<CancellationToken>())
            .Returns([comFalha, _cenario.Banca]);

        (await MontarAsync(horasAteOFim: 10)).Should().ContainSingle();

        RegistroDeLogDaBanca(comFalha);
    }

    [Fact(DisplayName = "O cancelamento encerra a montagem sem ser tratado como falha")]
    public async Task Montar_Cancelado_PropagaOCancelamento()
    {
        _cenario.NovoCadastro(_maria);
        using CancellationTokenSource cancelamento = new();
        _cenario.Chamadas.DoProcessoAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>())
            .Returns<Task<IReadOnlyList<Ingresso.Contracts.ChamadaPublicadaView>>>(async _ =>
            {
                await cancelamento.CancelAsync();
                throw new InvalidOperationException("A leitura foi interrompida.");
            });

        Func<Task> montar = () => _cenario.Aviso(Fim.AddHours(-1)).MontarAsync(cancelamento.Token);

        await montar.Should().ThrowAsync<OperationCanceledException>();
        _cenario.LogDoAviso.Registros.Should().BeEmpty();
    }

    private void RegistroDeLogDaBanca(BancaNaChamada banca)
    {
        RegistroDeLog registro = _cenario.LogDoAviso.Registros.Should().ContainSingle().Which;
        registro.Propriedades["BancaId"].Should().Be(banca.BancaId);
        registro.Propriedades["ChamadaId"].Should().Be(banca.ChamadaId);
        registro.Mensagem.Should().NotContain("detalhe").And.NotContain("@");
    }

    private Task<(Result<int> Resposta, IEnumerable<object> Mensagens)> AvisarAsync(IRegistroDePedidosDeEmail registro, int horasAteOFim) =>
        AvisarPreAnalisesSemConclusaoCommandHandler.Handle(
            new(), _cenario.Aviso(Fim.AddHours(-horasAteOFim)), registro, CancellationToken.None);

    private Task<IReadOnlyList<EnviarEmail>> MontarAsync(int horasAteOFim) =>
        _cenario.Aviso(Fim.AddHours(-horasAteOFim)).MontarAsync(CancellationToken.None);

    private Guid Identificador(string momento, DesignacaoNaBanca para, DateTimeOffset? fim = null) => IdentificadorDoPedidoDeEmail.De(
        Finalidade, _cenario.PreAnalise.Id.ToString("D"), _cenario.Banca.ChamadaId.ToString("D"),
        (fim ?? Fim).ToString("O", CultureInfo.InvariantCulture), momento, para.Id.ToString("D"));
}
