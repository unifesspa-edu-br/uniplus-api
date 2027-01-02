namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ResultadoDaChamada;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.EncaminhamentoAsBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// As versões do edital de um processo, as chamadas dele e as permissões de quem consulta, para os testes do resultado preliminar por
/// chamada.
/// </summary>
internal sealed class CenarioDoResultadoDaChamada
{
    internal const string Habilitacao = "habilitacao";
    internal const string Matricula = "matricula";
    internal const string Ato = "RESULTADO_DA_HABILITACAO";
    internal const string NomeDoAto = "Resultado preliminar da habilitação";

    internal static readonly DateTimeOffset Publicacao = new(2026, 3, 1, 12, 0, 0, TimeSpan.Zero);
    internal static readonly DateTimeOffset FimDoEnvio = Publicacao.AddDays(5);

    private readonly List<VersaoConfiguracao> _versoes = [];
    private readonly List<AtoDoProcesso> _atos = [];
    private readonly List<(Guid InscricaoId, AvaliacaoNaAnalise Avaliacao)> _avaliacoes = [];

    internal CenarioDoResultadoDaChamada()
    {
        Codecs.LeAVersao(Arg.Any<string>()).Returns(true);
        Processos.ExisteAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns(true);
        Processos.ObterVersoesAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns(_ => _versoes.ToList());
        Processos.ObterVersaoVigenteAsync(ProcessoId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(_ => _versoes.LastOrDefault());
        Atos.ListarDoProcessoAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns(_ => _atos.ToList());
        Chamadas.DoProcessoAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns(_ => ChamadasDoProcesso.ToList());
        Convocacoes.DaChamadaAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(chamada => Convocados.Where(convocado => convocado.ChamadaId == chamada.Arg<Guid>()).ToList());
        Avaliacoes.ContarPorBancaAsync(Arg.Any<ChamadaAvaliada>(), Arg.Any<CancellationToken>()).Returns([]);
        PermitirNasUnidades(UnidadesDeTeste.Cga);
        Dados = new(ProcessoId) { Situacao = SituacaoInscricao.Cancelada };
        ResponderPelosEnviosEEncaminhamentos();
        ResponderPeloFusoEPeloTipoDeAto();
        ResponderPelosTextosDosAtos();
    }

    internal Guid ProcessoId { get; } = Guid.CreateVersion7();
    internal DateTimeOffset Agora { get; set; } = FimDoEnvio.AddDays(1);
    internal List<ChamadaPublicadaView> ChamadasDoProcesso { get; } = [];
    internal List<ConvocacaoView> Convocados { get; } = [];
    internal List<FormularioEnviado> Enviados { get; } = [];
    internal IAvaliacoesDaConvocacaoRepository Avaliacoes { get; } = Substitute.For<IAvaliacoesDaConvocacaoRepository>();
    internal IAgendaDasBancasRepository Agenda { get; } = Substitute.For<IAgendaDasBancasRepository>();
    internal ILeitorDosEnviosDasInscricoes Envios { get; } = Substitute.For<ILeitorDosEnviosDasInscricoes>();
    internal IPreenchimentoDaConvocacaoRepository Preenchimentos { get; } = Substitute.For<IPreenchimentoDaConvocacaoRepository>();
    internal EncaminhamentosEmMemoria Encaminhamentos { get; } = new();

    /// <summary>As respostas das inscrições, que nenhuma pessoa do cenário tem: só a modalidade da convocação se conhece.</summary>
    internal CenarioDosDadosAnalisados Dados { get; }

    internal IResolvedorFusoInstitucional Fusos { get; } = Substitute.For<IResolvedorFusoInstitucional>();
    internal IProcessoSeletivoRepository Processos { get; } = Substitute.For<IProcessoSeletivoRepository>();
    internal IRegistroCodecsEnvelope Codecs { get; } = Substitute.For<IRegistroCodecsEnvelope>();
    internal IChamadasPublicadasReader Chamadas { get; } = Substitute.For<IChamadasPublicadasReader>();
    internal IConvocacaoReader Convocacoes { get; } = Substitute.For<IConvocacaoReader>();
    internal IAtoDoProcessoRepository Atos { get; } = Substitute.For<IAtoDoProcessoRepository>();
    internal IVerificadorDeAcesso Verificador { get; } = Substitute.For<IVerificadorDeAcesso>();
    internal ITipoAtoPublicadoReader Tipos { get; } = Substitute.For<ITipoAtoPublicadoReader>();
    internal IDocumentosDoResultadoRepository Documentos { get; } = Substitute.For<IDocumentosDoResultadoRepository>();
    internal IDocumentoAPublicarRepository Gravados { get; } = Substitute.For<IDocumentoAPublicarRepository>();
    /// <summary>Os textos dos atos de resultado que o cenário registra como publicados.</summary>
    internal List<DocumentoAPublicar> TextosDosAtos { get; } = [];

    internal ILeitorDosCalculosDaClassificacao Calculos { get; } = Substitute.For<ILeitorDosCalculosDaClassificacao>();
    internal IPrazoDeRecursoRepository PrazosDeRecurso { get; } = Substitute.For<IPrazoDeRecursoRepository>();

    /// <summary>A origem da lista: trocar o resumo dela é o mesmo que os dados terem mudado depois da geração.</summary>
    internal OrigemDeTeste Origem { get; } = new([]);

    internal ConfiguracaoVigenteDoProcesso Vigentes => new(Processos, Codecs);

    internal PassagemDoConvocadoPelosLugares Passagem => new(Dados.Inscricoes, Dados.Resolucao());

    internal LeituraDosCiclosDosItens Ciclos => new(Atos, new DeclaracoesDeCicloNovoDasVersoes(Processos, Codecs));

    internal ConsultaDosResultadosPreliminares Consulta() => new(
        Vigentes, Verificador, new ChamadasDoProcesso(Chamadas, Processos, Codecs), Ciclos, new RelogioFixo(Agora));

    internal ConsultaDoDocumentoDoResultado ConsultaDocumento() => new(Vigentes, Documentos, Gravados,
        new AcessoAosArquivosDoResultado(Verificador), new RelogioFixo(Agora),
        new DisponibilidadeDosArquivosDoResultado(Atos, Gravados), Calculos);

    internal ConferenciaDoResultadoPreliminar Conferencia() => new(
        Localizacao(), Ciclos, Contagens(), ConferenciaDosImpedimentos(), Verificador, new RelogioFixo(Agora),
        new ComplementoDaConferenciaDaChamada(Documentos, ConsultaLista(), new AcessoAosArquivosDoResultado(Verificador),
            ListaAssinadaDeTeste.Conferencia(Documentos, Gravados, Origem),
            new PublicacaoNaConferenciaDaChamada(Verificador, Gravados, Substitute.For<ICertameDivulgadoRepository>(), PrazosDeRecurso)));

    internal ConsultaDaListaDaChamada ConsultaLista() => new(
        new AcessoAPublicacaoDaChamada(new ItemDaChamada(Chamadas, Processos, Codecs, new RelogioFixo(Agora)),
            Substitute.For<IUnidadeDaFaseNaVersaoVigente>(), Verificador),
        Localizacao(), Documentos, ConsultaDocumento(), new AcessoAosArquivosDoResultado(Verificador),
        new EnvioDosConvocados(Envios), new RelogioFixo(Agora));

    internal PrazoPrevistoDoRecurso Prazos() => new(new CalculoDoPrazoDeRecurso(Fusos));

    private ContagensDaChamada Contagens() =>
        new(Avaliacoes, new EnvioDosConvocados(Envios), new EncaminhamentoDosConvocados(AnalisesDevidas()));

    internal ConferenciaDoQueImpedeOResultado ConferenciaDosImpedimentos() => new(
        new AnalisesDosConvocados(Avaliacoes, Passagem, Agenda), Fusos, Prazos(), new ConferenciaDoTipoDoItem(new ConferenciaDoTipoDeAto(Tipos)),
        new EnvioDosConvocados(Envios));

    internal void TipoVigente(bool vigente) => Tipos.ObterVigenteAsync(Ato, Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
        .Returns(vigente
            ? new TipoAtoPublicadoView(Ato, NomeDoAto, CongelaConfiguracao: false, UnicoPorObjeto: false, EfeitoIrreversivel: false, EhResultado: true)
            : null);

    private AnalisesDevidasDaConvocacao AnalisesDevidas() => new(Vigentes, Preenchimentos, Encaminhamentos, Passagem);

    internal LocalizacaoDaChamada Localizacao() => new(Vigentes, new ChamadasDoProcesso(Chamadas, Processos, Codecs), Convocacoes);

    internal void PermitirNasUnidades(params UnidadeResponsavelSnapshot[] unidades)
    {
        Verificador.PodeAsync(Arg.Any<PermissionRequirement>(), Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>())
            .Returns(chamada => ResultadoPara(unidades, chamada.Arg<ResourceContext?>()));
        Verificador.AvaliarAsync(Arg.Any<PermissionRequirement>(), Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>())
            .Returns(chamada => DecisaoDeAcessoDeTeste.Tomada(ResultadoPara(unidades, chamada.Arg<ResourceContext?>()),
                chamada.Arg<PermissionRequirement>(), chamada.Arg<ResourceContext?>()));
    }

    private static ResultadoDoAcesso ResultadoPara(UnidadeResponsavelSnapshot[] unidades, ResourceContext? recurso) =>
        unidades.Any(unidade => unidade.OrigemId == recurso!.UnidadeProprietariaId) ? ResultadoDoAcesso.Permitido : ResultadoDoAcesso.Negado;

    /// <summary>Confere quantas vezes a permissão de dado sensível foi perguntada, na unidade do cenário, sobre aquele tipo de alvo.</summary>
    internal Task<ResultadoDoAcesso> PerguntouPelosSensiveisAsync(string alvo, int vezes) => Verificador.Received(vezes).PodeAsync(
        PermissaoSelecao.DadosSensiveisConsultar.Requisito,
        Arg.Is<ResourceContext>(resource => resource.UnidadeProprietariaId == UnidadesDeTeste.Cga.OrigemId && resource.ResourceTipo == alvo),
        Arg.Any<CancellationToken>());

    /// <summary>Publica uma versão do edital, a primeira ou a que retifica a anterior.</summary>
    internal VersaoConfiguracao Publicar(ConfiguracaoDaVersaoDeTeste declarada)
    {
        DocumentoCongelado documento = new([(byte)(_versoes.Count + 1)], "0.0.22", "canonical-json/sha256@v1", new string('a', 64));
        DateTimeOffset instante = declarada.VigenteAPartirDe ?? Publicacao.AddDays(-30);
        VersaoConfiguracao versao = _versoes.Count == 0
            ? VersaoConfiguracao.Abrir(ProcessoId, documento, Guid.CreateVersion7(), "sub", instante)
            : VersaoConfiguracao.Suceder(_versoes[^1], documento, Guid.CreateVersion7(), "sub", instante);
        _versoes.Add(versao);
        EnvelopeReidratado reidratada = declarada.ConfiguracaoReidratada();
        Codecs.Reidratar(versao).Returns(Result<EnvelopeReidratado>.Success(reidratada));
        return versao;
    }

    internal void TornarIlegivel(VersaoConfiguracao versao) => Codecs.Reidratar(versao)
        .Returns(Result<EnvelopeReidratado>.Failure(new DomainError("EnvelopeCodec.ConteudoInvalido", "O conteúdo congelado não pôde ser lido.")));

    /// <summary>A versão publicada, com a distribuição de vagas informada no lugar da que ela tinha.</summary>
    internal void ComOfertas(VersaoConfiguracao versao, ConfiguracaoDaVersaoDeTeste declarada, params ConfiguracaoDistribuicaoVagas[] distribuicao)
    {
        EnvelopeReidratado anterior = declarada.ConfiguracaoReidratada();
        ConfiguracaoPublicada configuracao = OfertasDeTeste.ComDistribuicao(anterior.Configuracao, distribuicao);
        EnvelopeReidratado lida = new(configuracao, anterior.Dados, anterior.HashDocumento, anterior.FusoHorario,
            anterior.Retificacao, anterior.Conformidade, anterior.DadosDeCatalogo);
        Codecs.Reidratar(versao).Returns(Result<EnvelopeReidratado>.Success(lida));
    }

    internal ChamadaPublicadaView Chamar(VersaoConfiguracao versao, int numero = 1, string faseChave = Habilitacao)
    {
        ChamadaPublicadaView chamada = new(Guid.CreateVersion7(), numero, faseChave, versao.Id, Publicacao, Publicacao, FimDoEnvio, Excluida: false);
        ChamadasDoProcesso.Add(chamada);
        return chamada;
    }

    /// <summary>A chamada de uma versão cujo edital oferta os cursos dados e encerra o envio da habilitação no fim do envio do cenário.</summary>
    internal ChamadaPublicadaView ChamarComOfertas(FaseCronograma fase, params (Guid Id, string Nome)[] cursos)
    {
        ConfiguracaoDaVersaoDeTeste declarada = new(fase) { Formularios = [FormularioComFim(fase, FimDoEnvio)] };
        VersaoConfiguracao versao = Publicar(declarada);
        ComOfertas(versao, declarada, [.. cursos.Select(static curso => OfertasDeTeste.DistribuicaoDoCurso(curso.Id, curso.Nome, "AC"))]);
        return Chamar(versao);
    }

    /// <summary>Uma pessoa convocada numa vaga de cada curso, na ordem dada.</summary>
    internal ConvocacaoView[] ConvocarNosCursos(ChamadaPublicadaView chamada, params Guid[] cursos) =>
        [.. cursos.Select(curso => ConvocarNoCurso(chamada, curso))];

    private ConvocacaoView ConvocarNoCurso(ChamadaPublicadaView chamada, Guid curso)
    {
        ConvocacaoView convocado = Convocar(chamada);
        ConvocacaoView comCurso = convocado with { GrupoDeVagasDeOrigem = new(curso, "LB_EP", "Ampla") };
        Convocados[Convocados.IndexOf(convocado)] = comCurso;
        return comCurso;
    }

    internal ConvocacaoView Convocar(ChamadaPublicadaView chamada, Guid? inscricaoId = null, string modalidade = "LB_EP")
    {
        ConvocacaoView convocado = new(
            Guid.CreateVersion7(), chamada.ChamadaId, inscricaoId ?? Guid.CreateVersion7(), chamada.Numero, ProcessoId, chamada.FaseChave,
            chamada.VersaoConfiguracaoId, new PeriodoDeEnvioView(Publicacao, FimDoEnvio),
            new GrupoDeVagasDeOrigemView(Guid.CreateVersion7(), modalidade, "Modalidade de teste"));
        Convocados.Add(convocado);
        return convocado;
    }

    /// <summary>A pessoa enviou o formulário; sem convocação, é o da própria inscrição.</summary>
    internal void Enviar(Guid inscricaoId, Guid? convocacaoId, string formulario = "HABILITACAO") =>
        Enviados.Add(new(Guid.CreateVersion7(), inscricaoId, convocacaoId, formulario, Publicacao));

    /// <summary>A pessoa foi à banca, a primeira que o edital declara para a análise.</summary>
    internal void Encaminhar(ConvocacaoView convocado, Guid bancaId)
    {
        EncaminhamentoDaConvocacao encaminhamento = EncaminhamentoDaConvocacao.Criar(
            new(convocado.ChamadaId, NumeroDaChamada.Criar(convocado.NumeroDaChamada).Value!, ProcessoId, convocado.VersaoConfiguracaoId),
            new(convocado.Id, convocado.InscricaoId, convocado.GrupoDeVagasDeOrigem.ModalidadeCodigo), bancaId, bancaId, FimDoEnvio);
        AvaliacaoDaConvocacao avaliacao = AvaliacaoDaConvocacao.Do(encaminhamento);
        Encaminhamentos.Adicionar(encaminhamento, avaliacao);
        _avaliacoes.Add((convocado.InscricaoId, new(convocado.Id, bancaId, avaliacao.Id, ParecerVigenteId: null, convocado.InscricaoId)));
    }

    /// <summary>A banca deu o parecer das análises que a pessoa tinha nela.</summary>
    internal void Concluir(ConvocacaoView convocado)
    {
        for (int i = 0; i < _avaliacoes.Count; i++)
        {
            if (_avaliacoes[i].Avaliacao.ConvocacaoId == convocado.Id)
            {
                _avaliacoes[i] = (convocado.InscricaoId, _avaliacoes[i].Avaliacao with { ParecerVigenteId = Guid.CreateVersion7() });
            }
        }
    }

    internal void Substituir(ChamadaPublicadaView anterior, ChamadaPublicadaView nova) =>
        ChamadasDoProcesso[ChamadasDoProcesso.IndexOf(anterior)] = nova;

    /// <summary>Registra o ato que publica, para a chamada, o resultado da fase no primeiro ciclo.</summary>
    internal void PublicarResultado(FaseCronograma fase, ChamadaPublicadaView chamada) => _atos.Add(AtoDoProcesso.Registrar(
        new NovoAtoDoProcesso(
            Guid.CreateVersion7(), ProcessoId, Ato, NomeDoAto, "5/2026", new DateOnly(2026, 3, 10), "Diretor", "cga", "habilitacao-2026",
            TextoDoAto(), [], PublicacaoDoItem: PublicacaoDoItemDoEdital.Original(
                IdentidadeDoItemDoEdital.DaFase(fase, fase.Produtos.Single(produto => produto.Papel == PapelDaPublicacaoPrevista.Preliminar)), PublicacaoDoItemDoEdital.PrimeiroCiclo,
                contexto: new ContextoDaPublicacao(chamada.ChamadaId, chamada.VersaoConfiguracaoId))),
        FimDoEnvio.AddDays(1)).Value!);

    internal (Guid Anterior, Guid Atual) PublicarDoisCiclos(FaseCronograma fase, ChamadaPublicadaView chamada)
    {
        PublicarResultado(fase, chamada);
        AtoDoProcesso anterior = _atos[^1];
        DeclararNovoPreliminar(fase);
        PublicacaoDoItemDoEdital publicacao = PublicacaoDoItemDoEdital.Original(
            anterior.PublicacaoComContexto!.Item, 2, anterior.Id, new ContextoDaPublicacao(chamada.ChamadaId, chamada.VersaoConfiguracaoId));
        AtoDoProcesso atual = AtoDoProcesso.Registrar(new NovoAtoDoProcesso(
            Guid.CreateVersion7(), ProcessoId, Ato, NomeDoAto, "7/2026", new DateOnly(2026, 3, 12), "Diretor", "cga",
            "habilitacao-2026", Guid.CreateVersion7(), [], PublicacaoDoItem: publicacao), FimDoEnvio.AddDays(2)).Value!.ComOrdem(2);
        _atos.Add(atual);
        return (anterior.Id, atual.Id);
    }

    internal void DeclararNovoPreliminar(FaseCronograma fase)
    {
        VersaoConfiguracao versao = Publicar(new(fase)
        {
            CiclosNovos = [IdentidadeDoItemDoEdital.DaFase(fase, fase.Produtos.Single(produto => produto.Papel == PapelDaPublicacaoPrevista.Preliminar))],
            VigenteAPartirDe = Publicacao.AddDays(1),
        });
        AtoDoProcesso retificacao = AtoDoProcesso.Registrar(new NovoAtoDoProcesso(
            versao.AtoCriadorId, ProcessoId, "RETIFICACAO", "Retificação do edital", "6/2026", new DateOnly(2026, 3, 11),
            "Responsável de teste", "cga", "habilitacao-2026", Guid.CreateVersion7(), []), FimDoEnvio.AddDays(1)).Value!;
        _atos.Add(retificacao.ComOrdem(1));
    }

    /// <summary>Retifica o edital declarando novo resultado para o item da fase, depois de tudo o que já foi publicado.</summary>
    internal void RetificarComCicloNovo(FaseCronograma fase)
    {
        VersaoConfiguracao versao = Publicar(new(fase)
        {
            CiclosNovos = [IdentidadeDoItemDoEdital.DaFase(fase, fase.Produtos.Single())],
            VigenteAPartirDe = Publicacao.AddDays(1),
        });
        AtoDoProcesso retificacao = AtoDoProcesso.Registrar(
            new NovoAtoDoProcesso(
                versao.AtoCriadorId, ProcessoId, "RETIFICACAO", "Retificação do edital", "6/2026", new DateOnly(2026, 3, 11), "Responsável de teste", "cga",
                "habilitacao-2026", Guid.CreateVersion7(), []),
            FimDoEnvio.AddDays(1)).Value!;
        // Basta ser maior que a dos atos já publicados, que ficam com zero.
        _atos.Add(retificacao.ComOrdem(1));
    }

    /// <summary>Uma fase organizada em chamadas com um resultado preliminar cujo recurso é o do resultado consolidado.</summary>
    internal static FaseCronograma Fase(string chave, string codigo, int ordem, Guid origemId, UnidadeResponsavelSnapshot? unidade,
        params BancaRequerida[] bancas) => FaseComProdutos(chave, codigo, ordem, origemId, unidade, bancas, new(false));

    private static FaseCronograma FaseComProdutos(string chave, string codigo, int ordem, Guid origemId, UnidadeResponsavelSnapshot? unidade,
        BancaRequerida[] bancas, OpcoesDaFase opcoes)
    {
        ProdutoDaFase preliminar = ProdutoDaFase.Criar(Ato, PapelDaPublicacaoPrevista.Preliminar);
        ProdutoDaFase[] produtos = opcoes.ComDefinitivo ? [preliminar, ProdutoDaFase.Criar(Ato, PapelDaPublicacaoPrevista.Definitivo)] : [preliminar];
        return FaseCronograma.Criar(
            ChaveLocal.Criar(chave).Value!,
            OrigensDoTipoDeFaseDeTeste.Da(origemId, codigo, OrigemDataFase.NoEdital, agrupaEtapas: false, permitePedidoDeReenvio: false,
                coletaInscricao: false, coletaSolicitacaoIsencao: false).ComChamadas(true),
            new DecisoesDeCronogramaDaFase(ordem, Inicio: Publicacao, Fim: FimDoEnvio.AddDays(20), UnidadeResponsavel: unidade),
            new PublicacoesDaFase(produtos, RegraRecursoFase.Criar(
                RegrasDoCatalogoDeTeste.PrazoContadoDaPublicacaoDoAto.Referencia(), RecursoConsolidado(), preliminar.Id,
                opcoes.ComDefinitivo ? ProcedimentosDocumentais() : null).Value!),
            bancasRequeridas: bancas, assinantes: opcoes.Assinantes).Value!;
    }

    internal static FaseCronograma FaseDeHabilitacao(Guid? origemId = null, UnidadeResponsavelSnapshot? unidade = null) =>
        Fase(Habilitacao, "HABILITACAO", 1, origemId ?? Guid.CreateVersion7(), unidade ?? UnidadesDeTeste.Cga);

    internal static FaseCronograma FaseDeHabilitacaoComAssinantes(params string[] assinantes) =>
        FaseComProdutos(Habilitacao, "HABILITACAO", 1, Guid.CreateVersion7(), UnidadesDeTeste.Cga, [], new(false, assinantes));

    internal static FaseCronograma FaseDeHabilitacaoComDefinitivo(params BancaRequerida[] bancas) =>
        FaseComProdutos(Habilitacao, "HABILITACAO", 1, Guid.CreateVersion7(), UnidadesDeTeste.Cga, bancas, new(true));

    internal static FaseCronograma FaseComBancas(params BancaRequerida[] bancas) =>
        Fase(Habilitacao, "HABILITACAO", 1, Guid.CreateVersion7(), UnidadesDeTeste.Cga, bancas);

    internal static FaseCronograma FaseComBancasEAssinantes(string[] assinantes, params BancaRequerida[] bancas) =>
        FaseComProdutos(Habilitacao, "HABILITACAO", 1, Guid.CreateVersion7(), UnidadesDeTeste.Cga, bancas, new(false, assinantes));

    /// <summary>Uma etapa da habilitação com o próprio resultado preliminar, também consolidado por chamada.</summary>
    internal static EtapaProcesso EtapaComResultado(params BancaDaEtapa[] bancas)
    {
        ProdutoDaEtapa preliminar = ProdutoDaEtapa.Criar(Ato, PapelDaPublicacaoPrevista.Preliminar);
        EtapaProcesso etapa = CenarioDosProdutosPrevistos.Etapa("Análise documental", "HABILITACAO", preliminar);
        etapa.DefinirRecursos([RecursoDaEtapa.Criar(
            RegrasDoCatalogoDeTeste.PrazoContadoDaPublicacaoDoAto.Referencia(), RecursoConsolidado(), preliminar.Id).Value!])
            .IsSuccess.Should().BeTrue();
        etapa.DefinirBancas(bancas);
        return etapa;
    }

    /// <summary>Um formulário obrigatório da fase com o fim do envio declarado nele.</summary>
    internal static FormularioProcesso FormularioComFim(FaseCronograma fase, DateTimeOffset fim, string codigo = "HABILITACAO")
    {
        FormularioProcesso formulario = ApoioDoFormularioApresentado.Formulario(codigo, fase.Id, comComprovacao: false);
        formulario.DeclararPrazoDeEnvio(new JanelaDeTempo(null, fim));
        return formulario;
    }

    private void ResponderPelosEnviosEEncaminhamentos()
    {
        Dados.Publicar([]);
        Processos.ObterVersaoDoProcessoAsync(ProcessoId, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(pedido => _versoes.SingleOrDefault(versao => versao.Id == pedido.ArgAt<Guid>(1)));
        Envios.ListarAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(pedido => new EnviosDasInscricoes(
            [.. Enviados.Where(enviado => pedido.Arg<IReadOnlyCollection<Guid>>().Contains(enviado.InscricaoId))], []));
        Avaliacoes.ListarDasInscricoesAsync(Arg.Any<ChamadaAvaliada>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(pedido => _avaliacoes.Where(feita => pedido.Arg<IReadOnlyCollection<Guid>>().Contains(feita.InscricaoId))
                .Select(static feita => feita.Avaliacao).ToList());
    }

    private void ResponderPelosTextosDosAtos() =>
        Gravados.ListarDoProcessoAsync(ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(pedido => [.. TextosDosAtos.Where(texto => pedido.Arg<IReadOnlyCollection<Guid>>().Contains(texto.Id))]);

    private Guid TextoDoAto()
    {
        DocumentoAPublicar texto = DocumentoAPublicar.IniciarGerado(ProcessoId, "resultado.pdf", FormatoDeDocumento.Pdf, Agora.AddHours(1));
        TextosDosAtos.Add(texto);
        return texto.Id;
    }

    private void ResponderPeloFusoEPeloTipoDeAto()
    {
        Fusos.Resolver().Returns(Result<TimeZoneInfo>.Success(TimeZoneInfo.FindSystemTimeZoneById(FusoInstitucional.ZoneId)));
        TipoVigente(vigente: true);
    }

    private static ParametrosDeclaradosDoRecurso RecursoConsolidado() => ParametrosDoRecursoDeTeste.Declarados(48m, UnidadePrazo.Horas) with
    {
        FormaDeAberturaDoRecurso = FormaDeAberturaDoRecurso.ResultadoPreliminarConsolidado.Codigo(),
    };

    private readonly record struct OpcoesDaFase(bool ComDefinitivo, IReadOnlyList<string>? Assinantes = null);

    private static ProcedimentosDeRecurso ProcedimentosDocumentais() => ProcedimentosDeRecurso.De(
        [ProcedimentoDeRecursoDeclarado.De(TipoMotivoDeDecisao.AnaliseDocumental, null, RegrasDoCatalogoDeTeste.Recorrecao.Referencia())]);
}
