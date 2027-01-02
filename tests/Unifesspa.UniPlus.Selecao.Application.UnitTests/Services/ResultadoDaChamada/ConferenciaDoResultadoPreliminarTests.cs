namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ResultadoDaChamada;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static CenarioDoResultadoDaChamada;

public sealed class ConferenciaDoResultadoPreliminarTests
{
    private const string ComBanca = "LB_PPI";

    private readonly CenarioDoResultadoDaChamada _cenario = new();
    private readonly BancaRequerida _documental = BancasDeTeste.DaFase(TipoDeBanca.AnaliseDocumental);
    private readonly FaseCronograma _habilitacao;

    public ConferenciaDoResultadoPreliminarTests() => _habilitacao = FaseComBancas(_documental);

    [Fact(DisplayName = "A conferência traz a política da versão da chamada e o total de pessoas, cada uma contada uma vez")]
    public async Task Obter_PessoaConvocadaDuasVezes_ContaUmaVez()
    {
        ConfiguracaoDivulgacao politica = ConfiguracaoDivulgacao.Criar([ConfiguracaoDivulgacao.NumeroInscricao], null).Value!;
        ChamadaPublicadaView chamada = _cenario.Chamar(_cenario.Publicar(new(_habilitacao) { Divulgacao = politica }));
        Guid convocadaDuasVezes = _cenario.Convocar(chamada).InscricaoId;
        _cenario.Convocar(chamada, convocadaDuasVezes);
        _cenario.Convocar(chamada);

        ConferenciaDoResultadoPreliminarDto conferencia = await ObterAsync(chamada);

        conferencia.PoliticaDeDivulgacao.Should().BeEquivalentTo(
            new PoliticaDeDivulgacaoDoResultadoDto(1, [ConfiguracaoDivulgacao.NumeroInscricao], null));
        conferencia.TotalDePessoas.Should().Be(2);
    }

    [Fact(DisplayName = "A conferência identifica a chamada, a fase, o ciclo e o resultado")]
    public async Task Obter_Existente_IdentificaOResultado()
    {
        ChamadaPublicadaView chamada = _cenario.Chamar(_cenario.Publicar(new(_habilitacao)), numero: 2);

        ConferenciaDoResultadoPreliminarDto conferencia = await ObterAsync(chamada);

        conferencia.ChamadaId.Should().Be(chamada.ChamadaId);
        conferencia.ChamadaNumero.Should().Be(2);
        conferencia.FaseNome.Should().Be("Habilitação");
        conferencia.Ciclo.Should().Be(1);
        conferencia.FimDoEnvio.Should().Be(FimDoEnvio);
        conferencia.Produto.Should().Be(new ProdutoDoResultadoPreliminarDto(ProdutoId, NomeDoAto));
    }

    [Fact(DisplayName = "Cada banca de mérito diz quantas avaliações recebeu, concluiu e quantas faltam, com zero na que nada recebeu")]
    public async Task Obter_ComAvaliacoes_ContaPorBanca()
    {
        EtapaProcesso etapa = EtapaComResultado(BancasDeTeste.DaEtapa(TipoDeBanca.Heteroidentificacao));
        VersaoConfiguracao versao = _cenario.Publicar(new(_habilitacao) { Etapas = [etapa] });
        ChamadaPublicadaView chamada = _cenario.Chamar(versao);
        _cenario.Avaliacoes.ContarPorBancaAsync(new ChamadaAvaliada(_cenario.ProcessoId, versao.Id, chamada.ChamadaId), Arg.Any<CancellationToken>())
            .Returns([new AvaliacoesDaBanca(_documental.Id, Total: 5, Concluidas: 3)]);

        (await ObterAsync(chamada)).Bancas.Should().Equal(
            new BancaDoResultadoPreliminarDto(_documental.Id, "Banca de análise documental", 5, 3, 2),
            new BancaDoResultadoPreliminarDto(etapa.Bancas.Single().Id, "Banca de heteroidentificação", 0, 0, 0));
        (await ObterAsync(chamada, etapa.Produtos.Single().Id)).Bancas.Should().ContainSingle()
            .Which.BancaId.Should().Be(etapa.Bancas.Single().Id);
    }

    [Fact(DisplayName = "A banca que a unidade cadastrou entra na contagem por banca, com o nome que a unidade lhe deu")]
    public async Task Obter_BancaCadastradaPelaUnidade_EntraNaContagemComONome()
    {
        VersaoConfiguracao versao = _cenario.Publicar(new(_habilitacao));
        ChamadaPublicadaView chamada = _cenario.Chamar(versao);
        Guid cadastrada = Guid.CreateVersion7();
        _cenario.Processos.ListarBancasNoCadastroDaUnidadeAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>())
            .Returns([new BancaNoCadastroDaUnidade(cadastrada, _documental.Id, "Banca do campus")]);
        _cenario.Avaliacoes.ContarPorBancaAsync(new ChamadaAvaliada(_cenario.ProcessoId, versao.Id, chamada.ChamadaId), Arg.Any<CancellationToken>())
            .Returns([new AvaliacoesDaBanca(cadastrada, 2, 1)]);

        (await ObterAsync(chamada)).Bancas.Should().ContainSingle(banca => banca.BancaId == cadastrada)
            .Which.Should().Be(new BancaDoResultadoPreliminarDto(cadastrada, "Banca do campus", 2, 1, 1));
    }

    [Fact(DisplayName = "Bancas do mesmo tipo saem numeradas, e com a fase ou etapa quando o tipo está em mais de uma")]
    public async Task Obter_BancasDoMesmoTipo_NomesDistintos()
    {
        EtapaProcesso etapa = EtapaComResultado(
            BancasDeTeste.DaEtapa(TipoDeBanca.AnaliseDocumental, ChaveLocal.Criar("primeira").Value!),
            BancasDeTeste.DaEtapa(TipoDeBanca.AnaliseDocumental, ChaveLocal.Criar("segunda").Value!));
        ChamadaPublicadaView chamada = _cenario.Chamar(_cenario.Publicar(new(_habilitacao) { Etapas = [etapa] }));

        (await ObterAsync(chamada)).Bancas.Select(static banca => banca.Nome).Should().Equal(
            "Banca de análise documental (Habilitação)", "Banca de análise documental 1 (Análise documental)",
            "Banca de análise documental 2 (Análise documental)");
        (await ObterAsync(chamada, etapa.Produtos.Single().Id)).Bancas.Select(static banca => banca.Nome).Should().Equal(
            "Banca de análise documental 1", "Banca de análise documental 2");
    }

    [Fact(DisplayName = "Depois do fim do envio, conta quem não enviou nesta convocação; não contam o formulário da inscrição nem o envio em outra")]
    public async Task Obter_DepoisDoEnvio_ContaQuemNaoEnviou()
    {
        ChamadaPublicadaView chamada = ChamadaComFormulario(FimDoEnvio);
        ConvocacaoView enviou = _cenario.Convocar(chamada);
        ConvocacaoView emOutra = _cenario.Convocar(chamada);
        ConvocacaoView nasDuas = _cenario.Convocar(chamada);
        ConvocacaoView soNaInscricao = _cenario.Convocar(chamada);
        _cenario.Convocar(chamada);
        _cenario.Enviar(enviou.InscricaoId, enviou.Id);
        _cenario.Enviar(emOutra.InscricaoId, Guid.CreateVersion7());
        _cenario.Enviar(nasDuas.InscricaoId, Guid.CreateVersion7());
        _cenario.Enviar(nasDuas.InscricaoId, nasDuas.Id);
        _cenario.Enviar(soNaInscricao.InscricaoId, convocacaoId: null);

        (await ObterAsync(chamada)).SemEnvio.Should().Be(3);
    }

    [Fact(DisplayName = "Quem enviou só parte dos formulários obrigatórios da fase não concluiu o envio")]
    public async Task Obter_EnvioDeParteDosObrigatorios_ContaComoSemEnvio()
    {
        const string outroFormulario = "FORMULARIO_SOCIOECONOMICO";
        ChamadaPublicadaView chamada = _cenario.Chamar(_cenario.Publicar(new(_habilitacao)
        {
            Formularios = [FormularioComFim(_habilitacao, FimDoEnvio), FormularioComFim(_habilitacao, FimDoEnvio, outroFormulario)],
        }));
        ConvocacaoView enviouTudo = _cenario.Convocar(chamada);
        ConvocacaoView enviouParte = _cenario.Convocar(chamada);
        _cenario.Enviar(enviouTudo.InscricaoId, enviouTudo.Id);
        _cenario.Enviar(enviouTudo.InscricaoId, enviouTudo.Id, outroFormulario);
        _cenario.Enviar(enviouParte.InscricaoId, enviouParte.Id);

        (await ObterAsync(chamada)).SemEnvio.Should().Be(1);
    }

    [Fact(DisplayName = "Enquanto um formulário ainda recebe envio, a contagem de quem não enviou não vem, nem nula")]
    public async Task Obter_FormularioComFimPosterior_OmiteSemEnvio()
    {
        ChamadaPublicadaView chamada = ChamadaComFormulario(FimDoEnvio.AddDays(2));
        _cenario.Convocar(chamada);
        _cenario.Agora = FimDoEnvio.AddDays(2);

        ConferenciaDoResultadoPreliminarDto conferencia = await ObterAsync(chamada);

        conferencia.FimDoEnvio.Should().Be(FimDoEnvio.AddDays(2));
        conferencia.SemEnvio.Should().BeNull();
        JsonSerializer.SerializeToElement(conferencia, JsonSerializerOptions.Web).TryGetProperty("semEnvio", out _).Should().BeFalse();
        await _cenario.Envios.DidNotReceiveWithAnyArgs().ListarAsync(default!, default);
    }

    [Fact(DisplayName = "Enquanto o envio está aberto, a contagem de quem espera ir à banca não vem, nem nula, e nada se apura")]
    public async Task Obter_EnvioAberto_OmiteAguardamEncaminhamento()
    {
        ChamadaPublicadaView chamada = ChamadaComFormulario(FimDoEnvio);
        ConvocacaoView enviou = _cenario.Convocar(chamada);
        _cenario.Enviar(enviou.InscricaoId, enviou.Id);
        _cenario.Agora = FimDoEnvio;

        JsonElement corpo = JsonSerializer.SerializeToElement(await ObterAsync(chamada), JsonSerializerOptions.Web);

        corpo.TryGetProperty("aguardamEncaminhamento", out _).Should().BeFalse();
        await _cenario.Envios.DidNotReceiveWithAnyArgs().ListarAsync(default!, default);
    }

    [Fact(DisplayName = "Conta quem ainda vai à banca e, à parte, quem não tem banca para a modalidade; quem já foi e quem não enviou ficam fora")]
    public async Task Obter_ComEncaminhamentosPendentes_ContaOsDoisCasos()
    {
        ChamadaPublicadaView chamada = ChamadaComBancaDe(ComBanca);
        _cenario.Encaminhar(ConvocarQueEnviou(chamada, ComBanca), _documental.Id);
        ConvocarQueEnviou(chamada, ComBanca);
        ConvocarQueEnviou(chamada, ComBanca);
        ConvocarQueEnviou(chamada, "LI_EP");
        _cenario.Convocar(chamada, modalidade: ComBanca);

        ConferenciaDoResultadoPreliminarDto conferencia = await ObterAsync(chamada);

        conferencia.AguardamEncaminhamento.Should().Be(new AguardamEncaminhamentoDto(EsperandoBanca: 2, NaoDeterminado: 1));
        conferencia.SemEnvio.Should().Be(1);
        JsonSerializer.SerializeToElement(conferencia, JsonSerializerOptions.Web).GetProperty("aguardamEncaminhamento").EnumerateObject()
            .Select(static campo => campo.Name).Should().Equal("esperandoBanca", "naoDeterminado");
    }

    [Fact(DisplayName = "Quem falta ir só à pré-análise não aguarda encaminhamento para o resultado")]
    public async Task Obter_FaltaSoAPreAnalise_NaoAguarda()
    {
        BancaRequerida preAnalise = PreAnalise();
        FaseCronograma fase = FaseComBancas(_documental, preAnalise);
        ChamadaPublicadaView chamada = _cenario.Chamar(_cenario.Publicar(new(fase)
        {
            Formularios = [FormularioComFim(fase, FimDoEnvio)],
            Conferencias = new([.. new[] { _documental.Chave, preAnalise.Chave }.Select(static chave => new ConferenciaDaBancaDeclarada(
                chave, [ModalidadeDaConvocacaoCopiada.Criar(ComBanca, Guid.CreateVersion7())], []))]),
        }));
        _cenario.Encaminhar(ConvocarQueEnviou(chamada, ComBanca), _documental.Id);

        Result<ConferenciaDoResultadoPreliminarDto> conferencia = await _cenario.Conferencia().ObterAsync(
            new(_cenario.ProcessoId, fase.Id, chamada.ChamadaId, fase.Produtos.Single().Id), CancellationToken.None);

        conferencia.Value!.AguardamEncaminhamento.Should().Be(new AguardamEncaminhamentoDto(0, 0));
    }

    [Fact(DisplayName = "No resultado de uma etapa, quem falta ir a uma banca de fora dela não aguarda encaminhamento")]
    public async Task Obter_ResultadoDaEtapa_ContaSoAsBancasDela()
    {
        EtapaProcesso etapa = EtapaComResultado(BancasDeTeste.DaEtapa(TipoDeBanca.Heteroidentificacao));
        ChamadaPublicadaView chamada = ChamadaComBancaDe(ComBanca, etapa);
        _cenario.Encaminhar(ConvocarQueEnviou(chamada, ComBanca), etapa.Bancas.Single().Id);

        (await ObterAsync(chamada, etapa.Produtos.Single().Id)).AguardamEncaminhamento.Should().Be(new AguardamEncaminhamentoDto(0, 0));
        (await ObterAsync(chamada)).AguardamEncaminhamento.Should().Be(new AguardamEncaminhamentoDto(EsperandoBanca: 1, NaoDeterminado: 0));
    }

    [Fact(DisplayName = "Quem tem mais de um motivo para não se saber a banca conta uma vez, e só como não determinado")]
    public async Task Obter_DuasCausasNaMesmaPessoa_ContaUmaVez()
    {
        ChamadaPublicadaView chamada = ChamadaComBancaDe(ComBanca, EtapaQueDependeDaDeficiencia());
        ConvocarQueEnviou(chamada, "LI_EP");
        ConvocarQueEnviou(chamada, ComBanca);

        (await ObterAsync(chamada)).AguardamEncaminhamento.Should().Be(new AguardamEncaminhamentoDto(EsperandoBanca: 0, NaoDeterminado: 2));
    }

    [Fact(DisplayName = "Depois do envio, com todos encaminhados, as contagens vêm zeradas")]
    public async Task Obter_TodosEncaminhados_ContaZero()
    {
        ChamadaPublicadaView chamada = ChamadaComBancaDe(ComBanca);
        _cenario.Encaminhar(ConvocarQueEnviou(chamada, ComBanca), _documental.Id);

        (await ObterAsync(chamada)).AguardamEncaminhamento.Should().Be(new AguardamEncaminhamentoDto(0, 0));
    }

    [Fact(DisplayName = "Quando não dá para apurar por que bancas as pessoas passam, a consulta falha com o mesmo erro, em vez de omitir a contagem")]
    public async Task Obter_ApuracaoFalha_PropagaOErro()
    {
        ChamadaPublicadaView chamada = ChamadaComBancaDe(ComBanca, EtapaQueDependeDaDeficiencia());
        ConvocarQueEnviou(chamada, ComBanca);
        DomainError erro = new("ProcessoSeletivo.FusoInstitucionalNaoReconhecido", "O fuso da instituição não foi reconhecido.");
        _cenario.Dados.Fuso.Resolver().Returns(Result<TimeZoneInfo>.Failure(erro));

        (await ConsultarAsync(chamada, ProdutoId)).Error.Should().Be(erro);
    }

    [Fact(DisplayName = "Com o envio aberto, o único impedimento é o prazo de envio, com o instante no horário da instituição")]
    public async Task Obter_EnvioAberto_ImpedeSoPeloPrazoDeEnvio()
    {
        ChamadaPublicadaView chamada = ChamadaComBancaDe(ComBanca);
        ConvocarQueEnviou(chamada, ComBanca);
        _cenario.Agora = FimDoEnvio;

        (await ObterAsync(chamada)).Impedimentos.Should().Equal(new ImpedimentoDoResultadoDto(
            ResultadoDaChamadaErrorCodes.EnvioEmAberto, "O resultado só pode ser publicado depois de 06/03/2026 às 09h00, quando termina o envio."));
    }

    [Fact(DisplayName = "Depois do envio, impedem quem enviou e não foi à banca e a avaliação sem parecer; quem não enviou não impede")]
    public async Task Obter_ComPendencias_ImpedePorEncaminhamentoEParecer()
    {
        ChamadaPublicadaView chamada = ChamadaComBancaDe(ComBanca);
        ConvocacaoView concluida = ConvocarQueEnviou(chamada, ComBanca);
        _cenario.Encaminhar(concluida, _documental.Id);
        _cenario.Concluir(concluida);
        _cenario.Encaminhar(ConvocarQueEnviou(chamada, ComBanca), _documental.Id);
        ConvocarQueEnviou(chamada, ComBanca);
        _cenario.Convocar(chamada, modalidade: ComBanca);

        (await ObterAsync(chamada)).Impedimentos.Should().Equal(
            new ImpedimentoDoResultadoDto(
                ResultadoDaChamadaErrorCodes.EncaminhamentoPendente, "1 convocado está sem banca neste resultado ou ainda não foi a todas as devidas."),
            new ImpedimentoDoResultadoDto(
                ResultadoDaChamadaErrorCodes.AvaliacaoPendente, "Falta 1 avaliação. Conclua os pareceres nas bancas e confira de novo."));
    }

    [Fact(DisplayName = "Sem banca, sem parecer e sem calendário, as três recusas vêm juntas na ordem em que se resolvem")]
    public async Task Obter_TresCausas_ListaNaOrdem()
    {
        CenarioDoResultadoDaChamada cenario = new();
        ChamadaPublicadaView chamada = cenario.Chamar(cenario.Publicar(new(_habilitacao) { FimDoCalendario = new(2026, 3, 9) }));
        cenario.Encaminhar(cenario.Convocar(chamada), _documental.Id);
        cenario.Convocar(chamada);

        ConferenciaDoResultadoPreliminarDto conferencia = (await cenario.Conferencia()
            .ObterAsync(new(cenario.ProcessoId, _habilitacao.Id, chamada.ChamadaId, ProdutoId), CancellationToken.None)).Value!;

        conferencia.Impedimentos.Select(static impedimento => impedimento.Codigo).Should().Equal(
            ResultadoDaChamadaErrorCodes.EncaminhamentoPendente, ResultadoDaChamadaErrorCodes.AvaliacaoPendente,
            ContagemDoPrazoDeRecursoErrorCodes.CalendarioSemCobertura);
    }

    [Fact(DisplayName = "Impedem a publicação quem tem modalidade sem banca e quem não se sabe se passa pela etapa")]
    public async Task Obter_SemBancaParaAModalidadeOuIndeterminado_Impede()
    {
        ChamadaPublicadaView chamada = ChamadaComBancaDe(ComBanca, EtapaQueDependeDaDeficiencia());
        ConvocarQueEnviou(chamada, "LI_EP");
        ConvocacaoView semSaberSePassa = ConvocarQueEnviou(chamada, ComBanca);
        _cenario.Encaminhar(semSaberSePassa, _documental.Id);
        _cenario.Concluir(semSaberSePassa);

        (await ObterAsync(chamada)).Impedimentos.Should().ContainSingle().Which.Should().Be(new ImpedimentoDoResultadoDto(
            ResultadoDaChamadaErrorCodes.EncaminhamentoPendente, "2 convocados estão sem banca neste resultado ou ainda não foram a todas as devidas."));
    }

    [Fact(DisplayName = "Quem não passa por nenhuma banca do resultado também impede a publicação")]
    public async Task Obter_ConvocadoSemNenhumaBanca_Impede()
    {
        EtapaProcesso etapa = EtapaComResultado(BancasDeTeste.DaEtapa(TipoDeBanca.Heteroidentificacao));
        etapa.DefinirCondicaoDoPublico(ExibicaoDeTeste.Quando(ModalidadeDoCandidato.DadoDaConvocacao, Operador.Igual, ComBanca));
        ChamadaPublicadaView chamada = ChamadaComBancaDe(ComBanca, etapa);
        ConvocarQueEnviou(chamada, "LI_EP");

        (await ObterAsync(chamada, etapa.Produtos.Single().Id)).Impedimentos.Should().Equal(new ImpedimentoDoResultadoDto(
            ResultadoDaChamadaErrorCodes.EncaminhamentoPendente,
            "1 convocado está sem banca neste resultado ou ainda não foi a todas as devidas."));
    }

    [Fact(DisplayName = "Duas bancas de documentos que repartem as modalidades: a publicação não espera de cada convocado a banca da outra")]
    public async Task Obter_DocumentaisPorModalidade_CadaConvocadoEsperaSoASua()
    {
        BancaRequerida comRenda = BancasDeTeste.DaFase(TipoDeBanca.AnaliseDocumental, ChaveLocal.Criar("com_renda").Value!);
        BancaRequerida semRenda = BancasDeTeste.DaFase(TipoDeBanca.AnaliseDocumental, ChaveLocal.Criar("sem_renda").Value!);
        FaseCronograma fase = FaseComBancas(comRenda, semRenda);
        ChamadaPublicadaView chamada = _cenario.Chamar(_cenario.Publicar(new(fase)
        {
            Formularios = [FormularioComFim(fase, FimDoEnvio)],
            Conferencias = new([Atende(comRenda, ComBanca), Atende(semRenda, "LI_EP")]),
        }));
        ConcluirNaBanca(chamada, ComBanca, comRenda);
        ConcluirNaBanca(chamada, "LI_EP", semRenda);

        (await _cenario.Conferencia().ObterAsync(new(_cenario.ProcessoId, fase.Id, chamada.ChamadaId, fase.Produtos.Single().Id), CancellationToken.None))
            .Value!.Impedimentos.Should().ContainSingle().Which.Codigo.Should().Be(PublicacaoDoResultadoErrorCodes.DocumentoNaoGerado);
    }

    private void ConcluirNaBanca(ChamadaPublicadaView chamada, string modalidade, BancaRequerida banca)
    {
        ConvocacaoView convocado = ConvocarQueEnviou(chamada, modalidade);
        _cenario.Encaminhar(convocado, banca.Id);
        _cenario.Concluir(convocado);
    }

    private static ConferenciaDaBancaDeclarada Atende(BancaRequerida banca, string modalidade) =>
        new(banca.Chave, [ModalidadeDaConvocacaoCopiada.Criar(modalidade, Guid.CreateVersion7())], []);

    [Fact(DisplayName = "Com todos os pareceres dados, só falta gerar a lista")]
    public async Task Obter_TudoConcluido_SoFaltaALista()
    {
        ChamadaPublicadaView chamada = ChamadaComBancaDe(ComBanca);
        ConvocacaoView concluida = ConvocarQueEnviou(chamada, ComBanca);
        _cenario.Encaminhar(concluida, _documental.Id);
        _cenario.Concluir(concluida);

        (await ObterAsync(chamada)).Impedimentos.Should().ContainSingle().Which.Codigo.Should().Be(PublicacaoDoResultadoErrorCodes.DocumentoNaoGerado);
    }

    [Fact(DisplayName = "Já publicado o resultado na chamada, o impedimento é só esse e não há prazo previsto")]
    public async Task Obter_JaPublicadoNaChamada_SoEsseImpedimento()
    {
        ChamadaPublicadaView chamada = _cenario.Chamar(_cenario.Publicar(new(_habilitacao)));
        _cenario.Convocar(chamada);
        _cenario.PublicarResultado(_habilitacao, chamada);

        ConferenciaDoResultadoPreliminarDto conferencia = await ObterAsync(chamada);

        conferencia.Impedimentos.Select(static impedimento => impedimento.Codigo).Should()
            .Equal(AtoDoProcessoErrorCodes.ProdutoJaPublicado);
        conferencia.PrazoPrevisto.Should().BeNull();
    }

    [Fact(DisplayName = "O prazo previsto começa agora e conta pelo calendário da versão; sem calendário que o cubra, vem nulo")]
    public async Task Obter_PrazoPrevisto_SegueOCalendario()
    {
        ChamadaPublicadaView chamada = _cenario.Chamar(_cenario.Publicar(new(_habilitacao)));
        // Sábado, 7 de março: as 48 horas úteis são as de segunda e terça, no horário de Belém.
        PrazoPrevistoDoRecursoDto esperado = new(_cenario.Agora, new DateTimeOffset(2026, 3, 11, 3, 0, 0, TimeSpan.Zero));

        (await ObterAsync(chamada)).PrazoPrevisto.Should().Be(esperado);

        CenarioDoResultadoDaChamada semCobertura = new();
        ChamadaPublicadaView outra = semCobertura.Chamar(semCobertura.Publicar(new(_habilitacao) { FimDoCalendario = new(2026, 3, 9) }));
        ConferenciaDoResultadoPreliminarDto semPrazo = (await semCobertura.Conferencia()
            .ObterAsync(new(semCobertura.ProcessoId, _habilitacao.Id, outra.ChamadaId, ProdutoId), CancellationToken.None)).Value!;
        semPrazo.PrazoPrevisto.Should().BeNull();
        semPrazo.Impedimentos.Select(static impedimento => impedimento.Codigo).Should().Equal(ContagemDoPrazoDeRecursoErrorCodes.CalendarioSemCobertura, PublicacaoDoResultadoErrorCodes.DocumentoNaoGerado);
    }

    [Fact(DisplayName = "Sem reconhecer o fuso da instituição, a consulta falha em vez de omitir o prazo")]
    public async Task Obter_FusoNaoReconhecido_Falha()
    {
        ChamadaPublicadaView chamada = _cenario.Chamar(_cenario.Publicar(new(_habilitacao)));
        DomainError erro = new("ProcessoSeletivo.FusoInstitucionalNaoReconhecido", "O fuso da instituição não foi reconhecido.");
        _cenario.Fusos.Resolver().Returns(Result<TimeZoneInfo>.Failure(erro));

        (await ConsultarAsync(chamada, ProdutoId)).Error.Should().Be(erro);
    }

    [Fact(DisplayName = "Diz se a conta pode ver as pessoas pela permissão de dado sensível na unidade da fase, sem registrar acesso")]
    public async Task Obter_CapacidadeDeVerPessoas_NaoRegistra()
    {
        ChamadaPublicadaView chamada = _cenario.Chamar(_cenario.Publicar(new(_habilitacao)));

        (await ObterAsync(chamada)).ContaPodeVerPessoas.Should().BeTrue();
        _cenario.PermitirNasUnidades(UnidadesDeTeste.Ceps);
        (await ObterAsync(chamada)).ContaPodeVerPessoas.Should().BeFalse();

        await _cenario.PerguntouPelosSensiveisAsync(ResourceTiposSelecao.Inscricao, 2);
        // A outra pergunta pela mesma permissão é a de abrir os arquivos da lista, e só chega a ela quem publica na unidade.
        await _cenario.PerguntouPelosSensiveisAsync(ResourceTiposSelecao.FaseDoProcesso, 1);
        await _cenario.Verificador.DidNotReceiveWithAnyArgs().ExigirAsync(default!, default, default);
    }

    [Fact(DisplayName = "A retificação posterior não muda as bancas, a política nem o nome do resultado da chamada")]
    public async Task Obter_DepoisDaRetificacao_SegueAVersaoDaChamada()
    {
        ChamadaPublicadaView chamada = _cenario.Chamar(_cenario.Publicar(new(_habilitacao)));
        FaseCronograma retificada = Fase(Habilitacao, "HABILITACAO", 1, _habilitacao.TipoFaseOrigemId, UnidadesDeTeste.Cga,
            BancasDeTeste.DaFase(TipoDeBanca.Heteroidentificacao));
        _cenario.Publicar(new(retificada) { VigenteAPartirDe = Publicacao.AddDays(1), NomeDoAto = "Outro nome" });

        ConferenciaDoResultadoPreliminarDto conferencia = (await _cenario.Conferencia().ObterAsync(
            new(_cenario.ProcessoId, retificada.Id, chamada.ChamadaId, ProdutoId), CancellationToken.None)).Value!;

        conferencia.PoliticaDeDivulgacao.NumeroDaVersao.Should().Be(1);
        conferencia.Produto.Nome.Should().Be(NomeDoAto);
        conferencia.Bancas.Should().ContainSingle().Which.BancaId.Should().Be(_documental.Id);
    }

    [Fact(DisplayName = "O resultado que não existe na chamada dá a recusa única, sem contar nada")]
    public async Task Obter_ProdutoInexistente_NaoEncontrado()
    {
        ChamadaPublicadaView chamada = _cenario.Chamar(_cenario.Publicar(new(_habilitacao)));

        (await ConsultarAsync(chamada, Guid.CreateVersion7())).Error.Should().Be(ResultadoDaChamadaErrors.NaoEncontrado());
        await _cenario.Avaliacoes.DidNotReceiveWithAnyArgs().ContarPorBancaAsync(default!, default);
    }

    private static BancaRequerida PreAnalise() => BancaRequerida.Criar(
        ChaveLocal.Criar("pre-analise").Value!, TiposDeBancaCopiadosDeTeste.Com(TipoDeBanca.Entrevista, PapelDaBanca.ConfereEPedeReenvio), [],
        BancasDeTeste.Regra());

    private Guid ProdutoId => _habilitacao.Produtos.Single().Id;

    private ChamadaPublicadaView ChamadaComFormulario(DateTimeOffset fim) =>
        _cenario.Chamar(_cenario.Publicar(new(_habilitacao) { Formularios = [FormularioComFim(_habilitacao, fim)] }));

    private ChamadaPublicadaView ChamadaComBancaDe(string modalidade, params EtapaProcesso[] etapas) =>
        _cenario.Chamar(_cenario.Publicar(new(_habilitacao)
        {
            Etapas = etapas,
            Formularios = [FormularioComFim(_habilitacao, FimDoEnvio)],
            Conferencias = new([new ConferenciaDaBancaDeclarada(
                _documental.Chave, [ModalidadeDaConvocacaoCopiada.Criar(modalidade, Guid.CreateVersion7())], [])]),
        }));

    // Nenhuma pessoa do cenário respondeu à pergunta: não se sabe se ela passa pela etapa.
    private static EtapaProcesso EtapaQueDependeDaDeficiencia()
    {
        EtapaProcesso etapa = EtapaComResultado(BancasDeTeste.DaEtapa(TipoDeBanca.Heteroidentificacao));
        etapa.DefinirCondicaoDoPublico(ExibicaoDeTeste.Quando(CenarioDosDadosAnalisados.Deficiencia, Operador.Igual, "FISICA"));
        return etapa;
    }

    private ConvocacaoView ConvocarQueEnviou(ChamadaPublicadaView chamada, string modalidade)
    {
        ConvocacaoView convocado = _cenario.Convocar(chamada, modalidade: modalidade);
        _cenario.Enviar(convocado.InscricaoId, convocado.Id);
        return convocado;
    }

    private async Task<ConferenciaDoResultadoPreliminarDto> ObterAsync(ChamadaPublicadaView chamada, Guid? produtoId = null)
    {
        Result<ConferenciaDoResultadoPreliminarDto> resultado = await ConsultarAsync(chamada, produtoId ?? ProdutoId);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        return resultado.Value!;
    }

    private Task<Result<ConferenciaDoResultadoPreliminarDto>> ConsultarAsync(ChamadaPublicadaView chamada, Guid produtoId) =>
        _cenario.Conferencia().ObterAsync(new(_cenario.ProcessoId, _habilitacao.Id, chamada.ChamadaId, produtoId), CancellationToken.None);
}
