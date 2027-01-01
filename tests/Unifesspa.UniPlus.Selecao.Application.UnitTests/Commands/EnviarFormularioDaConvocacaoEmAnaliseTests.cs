namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static CenarioDoRascunhoDaConvocacao;
using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.Convocacoes.ApoioDosPedidosDeReenvio;
using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca.ConfiguracaoComConsultaAoInepDeTeste;

/// <summary>O novo envio do formulário que declara não aceitar envio com o cadastro em análise (UNI-REQ-0625).</summary>
public sealed class EnviarFormularioDaConvocacaoEmAnaliseTests
{
    private readonly BancaDaEtapa _analise = BancaQueAvaliaCadastrosDeTeste.Criar();
    private readonly BancaDaEtapa _preAnalise = BancaQueAvaliaCadastrosDeTeste.QueConfereEPedeReenvio();
    private readonly BancaDaEtapa _deOutraFase = BancaQueAvaliaCadastrosDeTeste.QueConfereEPedeReenvio();

    [Theory(DisplayName = "Com alguém com o cadastro, na pré-análise ou na análise, o novo envio é recusado e nada se grava")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_CadastroEmAnalise_Recusa(bool naPreAnalise)
    {
        CenarioDoEnvioDoFormulario cenario = Reenvio(permite: false);
        ComOCadastroEm(cenario.Avaliacoes, cenario.Convocacao, naPreAnalise ? _preAnalise.Id : _analise.Id);

        Result<EnvioRegistrado> enviado = await cenario.EnviarAsync();

        enviado.Errors.Select(static e => e.Error.Code).Should().Equal(PreenchimentoDaConvocacaoErrorCodes.CadastroEmAnalise);
        await cenario.Convocacao.Preenchimentos.DidNotReceiveWithAnyArgs().GravarEnvioAsync(default!, default);
        await cenario.Comprovantes.DidNotReceiveWithAnyArgs().AdicionarComprovanteAsync(default!, default);
    }

    [Fact(DisplayName = "Sem ninguém com o cadastro em análise, o novo envio é aceito")]
    public async Task Handle_CadastroLivreOuConcluido_Aceita()
    {
        CenarioDoEnvioDoFormulario cenario = Reenvio(permite: false);
        ComOCadastroEm(cenario.Avaliacoes, cenario.Convocacao);

        (await cenario.EnviarAsync()).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "O cadastro em análise numa banca que não lê o formulário não impede o envio")]
    public async Task Handle_BancaQueNaoLeOFormulario_Aceita()
    {
        CenarioDoEnvioDoFormulario cenario = Reenvio(permite: false);
        ComOCadastroEm(cenario.Avaliacoes, cenario.Convocacao, _deOutraFase.Id);

        (await cenario.EnviarAsync()).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "Com o prazo encerrado, a recusa do prazo sai junto com a da análise")]
    public async Task Handle_PrazoEncerradoECadastroEmAnalise_DizAsDuas()
    {
        CenarioDoEnvioDoFormulario cenario = Reenvio(permite: false);
        cenario.Convocacao.Agora = Fim.AddDays(1);
        ComOCadastroEm(cenario.Avaliacoes, cenario.Convocacao, _analise.Id);

        Result<EnvioRegistrado> enviado = await cenario.EnviarAsync();

        enviado.Errors.Select(static e => e.Error.Code).Should().HaveCount(2)
            .And.EndWith(PreenchimentoDaConvocacaoErrorCodes.CadastroEmAnalise);
    }

    [Fact(DisplayName = "No corpo que não se lê, a recusa da análise sai antes da recusa do corpo")]
    public async Task Handle_CorpoIlegivelECadastroEmAnalise_DizAsDuas()
    {
        CenarioDoEnvioDoFormulario cenario = Reenvio(permite: false);
        cenario.Convocacao.Recebido = new(Aceites: [new(null, null, null, null)]);
        ComOCadastroEm(cenario.Avaliacoes, cenario.Convocacao, _analise.Id);

        string[] codigos = [.. (await cenario.EnviarAsync()).Errors.Select(static e => e.Error.Code)];

        codigos.Should().HaveCountGreaterThan(1).And.StartWith(PreenchimentoDaConvocacaoErrorCodes.CadastroEmAnalise);
        codigos[1..].Should().NotContain(PreenchimentoDaConvocacaoErrorCodes.CadastroEmAnalise);
    }

    [Theory(DisplayName = "O formulário que permite, e o que nada declara, se enviam de novo sem consultar a análise")]
    [InlineData(true)]
    [InlineData(null)]
    public async Task Handle_FormularioPermite_AceitaSemConsultar(bool? permite)
    {
        CenarioDoEnvioDoFormulario cenario = Reenvio(permite);
        ComOCadastroEm(cenario.Avaliacoes, cenario.Convocacao, _analise.Id);

        (await cenario.EnviarAsync()).IsSuccess.Should().BeTrue();
        await cenario.Avaliacoes.DidNotReceiveWithAnyArgs().ListarBancasComCadastroEmAnaliseAsync(default, default, default);
    }

    [Fact(DisplayName = "O primeiro envio não espera a análise")]
    public async Task Handle_PrimeiroEnvio_AceitaSemConsultar()
    {
        CenarioDoEnvioDoFormulario cenario = new(Versao(permite: false));
        ComOCadastroEm(cenario.Avaliacoes, cenario.Convocacao, _analise.Id);

        (await cenario.EnviarAsync()).IsSuccess.Should().BeTrue();
        await cenario.Avaliacoes.DidNotReceiveWithAnyArgs().ListarBancasComCadastroEmAnaliseAsync(default, default, default);
    }

    [Fact(DisplayName = "A lista das convocações diz que o envio não é aceito, com o código e o texto do envio")]
    public async Task Listar_CadastroEmAnalise_DizOImpedimento()
    {
        CenarioDoRascunhoDaConvocacao convocacao = new(Versao(permite: false)) { EnviadoNesta = true };
        ComOCadastroEm(convocacao.Avaliacoes, convocacao, _analise.Id);

        FormularioDaConvocacaoResumoDto resumo = (await convocacao.ListarAsync()).Value!.Single().Formularios.Single();

        resumo.AceitaEnvio.Should().BeFalse();
        resumo.ImpedimentosDoEnvio.Should().ContainSingle().Which.Codigo.Should().Be(PreenchimentoDaConvocacaoErrorCodes.CadastroEmAnalise);
    }

    [Fact(DisplayName = "Com a pré-análise concluída no meio da leitura, a lista não mostra o envio liberado sem o pedido")]
    public async Task Listar_PreAnaliseConcluidaEntreAsLeituras_NaoLiberaOEnvioSemOPedido()
    {
        CenarioDoRascunhoDaConvocacao convocacao = new(Versao(permite: false)) { EnviadoNesta = true };
        ConcluirAPreAnaliseDepoisDaPrimeiraLeitura(convocacao);

        FormularioDaConvocacaoResumoDto resumo = (await convocacao.ListarAsync()).Value!.Single().Formularios.Single();

        (resumo.AceitaEnvio, resumo.ItensComPedidoDeReenvio).Should().Be((false, 1));
    }

    [Fact(DisplayName = "A abertura do formulário diz que o envio não é aceito, com o código e o texto do envio")]
    public async Task Abrir_CadastroEmAnalise_DizOImpedimento()
    {
        CenarioDoRascunhoDaConvocacao convocacao = new(Versao(permite: false)) { EnviadoNesta = true };
        ComOCadastroEm(convocacao.Avaliacoes, convocacao, _analise.Id);

        Result<FormularioDaConvocacaoDto> aberto = await convocacao.AbrirAsync();

        aberto.IsSuccess.Should().BeTrue();
        FormularioDaConvocacaoResumoDto resumo = aberto.Value!.Resumo;
        resumo.AceitaEnvio.Should().BeFalse();
        resumo.ImpedimentosDoEnvio.Should().ContainSingle().Which.Codigo.Should().Be(PreenchimentoDaConvocacaoErrorCodes.CadastroEmAnalise);
    }

    [Fact(DisplayName = "Com o e-mail não confirmado e o cadastro em análise, as duas recusas saem, a da análise antes")]
    public async Task Handle_EmailNaoConfirmadoECadastroEmAnalise_DizAsDuas()
    {
        const string endereco = "fernanda.drumond@gmail.com";
        CenarioDoEnvioDoFormulario cenario = new(Versao(permite: false, ComEmail()));
        cenario.OpcoesDaConfirmacao.PedidoDeConfirmacao = "OBRIGATORIO";
        cenario.Convocacao.EnviadoNesta = true;
        cenario.Convocacao.Recebido = new(RespostasComEmail(endereco));
        ComOCadastroEm(cenario.Avaliacoes, cenario.Convocacao, _analise.Id);

        string[] codigos = [.. (await cenario.EnviarAsync()).Errors.Select(static e => e.Error.Code)];

        codigos.Should().Equal(PreenchimentoDaConvocacaoErrorCodes.CadastroEmAnalise, PreenchimentoDaConvocacaoErrorCodes.EmailNaoConfirmado);
    }

    private CenarioDoEnvioDoFormulario Reenvio(bool? permite)
    {
        CenarioDoEnvioDoFormulario cenario = new(Versao(permite));
        cenario.Convocacao.EnviadoNesta = true;
        return cenario;
    }

    private static void ComOCadastroEm(IAvaliacoesDaConvocacaoRepository avaliacoes, CenarioDoRascunhoDaConvocacao convocacao,
        params Guid[] bancas) =>
        avaliacoes.ListarBancasComCadastroEmAnaliseAsync(convocacao.InscricaoId, convocacao.ConvocacaoId, Arg.Any<CancellationToken>())
            .Returns(bancas);

    // A primeira leitura, seja qual for, vê o cadastro antes da conclusão: em análise e sem pedido. A seguinte já a vê feita.
    private void ConcluirAPreAnaliseDepoisDaPrimeiraLeitura(CenarioDoRascunhoDaConvocacao convocacao)
    {
        IReadOnlyList<ConclusaoDaConvocacao> concluidas = [new(ConclusaoComPedido(convocacao), _preAnalise.Id)];
        int leituras = 0;
        convocacao.Avaliacoes.ListarBancasComCadastroEmAnaliseAsync(default, default, default)
            .ReturnsForAnyArgs(_ => leituras++ == 0 ? [_preAnalise.Id] : []);
        convocacao.Avaliacoes.ListarConclusoesDaConvocacaoAsync(default, default, default)
            .ReturnsForAnyArgs(_ => leituras++ == 0 ? [] : concluidas);
    }

    private ConclusaoDaPreAnalise ConclusaoComPedido(CenarioDoRascunhoDaConvocacao convocacao)
    {
        DesignacaoNaBanca designacao = Avaliadora();
        ItemCifradoDoPedido item = new(Guid.CreateVersion7(), new(null, Dado, null),
            ConteudoCifradoDoParecer.Reidratar([1]), Resumo("Pescadora"));
        ConclusaoCifrada cifrada = new(Guid.CreateVersion7(), ConteudoCifradoDasMarcacoes.Reidratar([2]), null,
            [new(Formulario, null, [item])], []);
        return Assumida(convocacao, _preAnalise, designacao)
            .ConcluirPreAnalise(designacao, cifrada, [Guid.CreateVersion7()], null, Inicio).Value!;
    }

    private static EnvelopeReidratado ComEmail() =>
        FormularioDaInscricaoDeTeste.EnvelopeCom(new FormularioDaInscricaoDeTeste(
            Formulario, Obrigatorio: true, [Dado, EnderecoDoGmail.CodigoDoDado], []));

    private static Dictionary<string, JsonElement> RespostasComEmail(string endereco)
    {
        Dictionary<string, JsonElement> respostas = Resposta(Dado, "Pescadora");
        respostas[EnderecoDoGmail.CodigoDoDado] = JsonSerializer.SerializeToElement(endereco);
        return respostas;
    }

    // A versão do formulário, com a etapa da pré-análise e a da banca que decide ligadas à fase que o recebe.
    private EnvelopeReidratado Versao(bool? permite, EnvelopeReidratado? lida = null)
    {
        lida ??= EnvelopeDoFormulario();
        FormularioProcesso formulario = lida.Configuracao.Coleta.Formularios[0];
        formulario.DeclararEnvioComOCadastroEmAnalise(permite);
        FaseCronograma fase = lida.Configuracao.Cronograma.CronogramaFases.Single(f => f.Id == formulario.FaseId);
        AvaliacaoDeclarada avaliacao = lida.Configuracao.Avaliacao;
        ConfiguracaoPublicada comAsBancas = new(lida.Configuracao.Cronograma,
            new AvaliacaoDeclarada(
                [.. avaliacao.Etapas, Etapa("pre_analise", _preAnalise, fase, new(fase.Chave.Valor, null, null)),
                    Etapa("analise", _analise, fase, new(null, null, null)),
                    Etapa("pre_analise_de_outra_fase", _deOutraFase, fase, new("outra_fase", null, null))],
                avaliacao.CriteriosDesempate, avaliacao.Classificacao),
            lida.Configuracao.Vagas, lida.Configuracao.Exigencias, lida.Configuracao.Coleta, lida.Configuracao.DivulgacaoETaxa, null);
        return new(comAsBancas, lida.Dados, lida.HashDocumento, lida.FusoHorario, retificacao: null, conformidade: null, lida.DadosDeCatalogo);
    }

    private static EtapaProcesso Etapa(string chave, BancaDaEtapa banca, FaseCronograma fase, VinculosDaPreAnalise vinculos)
    {
        EtapaProcesso etapa = EtapaProcesso.Criar(Chave(chave),
            new IdentificacaoDaEtapa(chave, CaraterEtapa.Conferencia,
                TipoEtapaSnapshot.CriarComCaracteristicas(Guid.CreateVersion7(), "CONFERENCIA", "Conferência", new(false, false, false, false, true)).Value!,
                1, fase.Codigo, vinculos),
            new DeclaracaoDaAvaliacaoDaEtapa(null, null, null, null, null, null, null)).Value!;
        etapa.DefinirBancas([banca]);
        return etapa;
    }
}
