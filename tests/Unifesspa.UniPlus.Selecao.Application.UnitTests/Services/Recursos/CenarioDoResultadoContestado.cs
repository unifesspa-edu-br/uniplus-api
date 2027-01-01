namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using NSubstitute;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O resultado publicado de uma chamada: o cadastro que a banca analisou, o parecer que o ato publicou e as leituras que a montagem
/// do resultado contestado faz.
/// </summary>
internal sealed class CenarioDoResultadoContestado
{
    internal const string MotivoDescrito = "O documento está ilegível.";
    internal const string TextoDoAceite = "Os documentos atendem ao edital.";

    private static readonly DateTimeOffset Instante = new(2027, 2, 2, 12, 0, 0, TimeSpan.Zero);

    private readonly Dictionary<Guid, (ParecerDaBanca Parecer, DecisoesDoParecer Decisoes)> _pareceres = [];
    private readonly Dictionary<Guid, DocumentosDoComprovanteEmitido> _emitidos = [];
    private readonly MotivoDeDecisao _motivo;
    private readonly TipoMotivoDeDecisao _tipo;

    internal CenarioDoResultadoContestado(CenarioDosDocumentosDoCadastro? cadastros = null,
        TipoMotivoDeDecisao tipo = TipoMotivoDeDecisao.AnaliseDocumental)
    {
        Cadastros = cadastros ?? new();
        _tipo = tipo;
        _motivo = MotivoDeDecisao.Criar(new CamposDoMotivo(
            tipo.Codigo(), "DOCUMENTO_ILEGIVEL", MotivoDescrito, null, SentidoDoMotivo.Desfavoravel)).Value!;
        Avaliacoes.ListarPareceresAsync(default!, default).ReturnsForAnyArgs(chamada =>
            (IReadOnlyList<ParecerDaBanca>)[.. chamada.Arg<IReadOnlyCollection<Guid>>().Select(id => _pareceres[id].Parecer)]);
        Cifrador.DecifrarDecisoesAsync(default!, default).ReturnsForAnyArgs(chamada =>
            (IReadOnlyList<DecisoesDoParecer>)[.. chamada.Arg<IReadOnlyList<ParecerDaBanca>>().Select(parecer => _pareceres[parecer.Id].Decisoes)]);
        Comprovantes.ListarDocumentosAsync(default, default!, default).ReturnsForAnyArgs(chamada =>
            (IReadOnlyList<DocumentosDoComprovanteEmitido>)[.. chamada.Arg<IReadOnlyCollection<Guid>>()
                .Where(_emitidos.ContainsKey).Select(id => _emitidos[id])]);
    }

    internal CenarioDosDocumentosDoCadastro Cadastros { get; }

    internal IEncaminhamentosDaConvocacaoRepository Encaminhamentos { get; } = Substitute.For<IEncaminhamentosDaConvocacaoRepository>();

    internal IResultadosDasAvaliacoesRepository Resultados { get; } = Substitute.For<IResultadosDasAvaliacoesRepository>();

    internal IAvaliacoesDaConvocacaoRepository Avaliacoes { get; } = Substitute.For<IAvaliacoesDaConvocacaoRepository>();

    internal ICifradorDoParecer Cifrador { get; } = Substitute.For<ICifradorDoParecer>();

    internal IMotivoDeDecisaoDoProcessoRepository Motivos { get; } = Substitute.For<IMotivoDeDecisaoDoProcessoRepository>();

    internal IAgendaDasBancasRepository Agenda { get; } = Substitute.For<IAgendaDasBancasRepository>();

    internal IComprovanteDaInscricaoRepository Comprovantes { get; } = Substitute.For<IComprovanteDaInscricaoRepository>();

    internal MontagemDoResultadoContestado Montagem => new(
        new LeituraDaPessoaNasBancas(Encaminhamentos, Resultados, Avaliacoes, Cifrador, Substitute.For<IConvocacaoReader>()),
        Avaliacoes, Cifrador,
        new LeituraDoCadastroContestado(
            Encaminhamentos, Cadastros.Processo.Configuracoes, Cadastros.ItensAbertos(), Comprovantes),
        Motivos, Agenda);

    /// <summary>O resultado contestado como a consulta do recurso o monta.</summary>
    internal async Task<ResultadoContestadoParaABancaDto> MontarAsync(CadastroALer cadastro)
    {
        ConfiguracaoPublicada configuracao = Configuracao();

        return (await Montagem.MontarAsync(Aberto(cadastro, configuracao), Resultado(cadastro, configuracao), CancellationToken.None))
            .ValorEsperado();
    }

    /// <summary>O ato publica que a pessoa não concluiu o envio.</summary>
    internal void PublicarSemEnvio() => Publicar(OrigemDoResultadoDaAvaliacao.SemEnvio, avaliacao: null);

    internal async Task<FaltaPublicadaDaAvaliacao> PublicarFaltaAsync(CadastroALer cadastro)
    {
        ParecerDaBanca parecer = await PublicarParecerAsync(cadastro);
        FaltaPublicadaDaAvaliacao falta = new(parecer.AvaliacaoId, cadastro.Cadastro.Banca.Id, Guid.NewGuid());
        Resultados.ListarDoAtoAsync(default, default, default!, default).ReturnsForAnyArgs(
            [new ResultadoPublicadoDaAvaliacao(Guid.NewGuid(), Cadastros.Processo.InscricaoId, OrigemDoResultadoDaAvaliacao.Falta, null, falta)]);
        Agenda.LerMotivoDaFaltaPublicadaAsync(falta, default).ReturnsForAnyArgs(_motivo.Id);
        return falta;
    }

    /// <summary>
    /// O ato publica o parecer de um ato individual, tomado sobre os documentos como estão agora: indeferido quando algum documento
    /// não foi aceito.
    /// </summary>
    /// <param name="cadastro">O cadastro que a banca analisou.</param>
    /// <param name="naoAceitos">As exigências dos documentos não aceitos.</param>
    /// <param name="quem">A conta de quem registrou o parecer.</param>
    internal async Task<ParecerDaBanca> PublicarParecerAsync(
        CadastroALer cadastro, Guid[]? naoAceitos = null, string quem = "avaliadora")
    {
        ItensDoCadastro itens = await EmitirComprovantesAsync(cadastro);
        ParecerDaBanca parecer = Registrar(cadastro, itens, quem);
        DecisoesDoParecer decisoes = Decidir(parecer, itens, naoAceitos ?? []);

        return Publicar(cadastro, parecer, decisoes);
    }

    /// <summary>O ato publica o parecer de uma votação, que não decide documento a documento.</summary>
    internal async Task<ParecerDaBanca> PublicarVotacaoAsync(CadastroALer cadastro, params Guid[] comprovantesConferidos)
    {
        await EmitirComprovantesAsync(cadastro);
        DesignacaoNaBanca designacao = Designacao(cadastro, "presidencia");
        VotacaoDaAvaliacao votacao = VotacaoDaAvaliacao.Criar(Guid.CreateVersion7(), 1,
            new(new ApuracaoDaVotacao(SentidoDoMotivo.Desfavoravel, 3, 0), FormaDoResultado.Unanimidade), [], null, Instante);
        ParecerDaBanca parecer = ParecerDaBanca.DaVotacao(votacao, designacao, new ParecerCifrado(Guid.CreateVersion7(),
            ConteudoCifradoDoParecer.Reidratar([1]), [], ConteudoCifradoDasMarcacoes.Reidratar([2])), comprovantesConferidos, null, Instante);
        ConteudoDoParecer conteudo = new(parecer.Id, Deferida: false, _motivo.Id, "A banca não reconheceu o direito.")
        {
            ItensDoEdital = ["9.14"],
        };

        return Publicar(cadastro, parecer, new(conteudo, []));
    }

    // Cada comprovante registra os arquivos que os documentos dele têm quando a banca decide.
    private async Task<ItensDoCadastro> EmitirComprovantesAsync(CadastroALer cadastro)
    {
        ItensDoCadastro itens = await Cadastros.ListarItensAsync(cadastro);
        foreach (IGrouping<ComprovanteDoEnvio, DocumentoDoCadastro> envio in itens.Lido.Documentos
            .Where(static documento => documento.Comprovante is not null)
            .GroupBy(static documento => documento.Comprovante!))
        {
            _emitidos[envio.Key.Id] = new(envio.Key.Id, envio.Key.ConvocacaoId, envio.Key.Instante, [.. envio.Select(Registrado)]);
        }

        return itens;
    }

    private static DocumentoDoComprovante Registrado(DocumentoDoCadastro documento) => new(
        documento.Exigencia.Id, documento.Exigencia.TipoDocumentoCodigo, documento.Exigencia.TipoDocumentoNome,
        documento.Exigencia.Obrigatorio, "SATISFEITA", documento.OcorrenciaId, ConsequenciaDoDescumprimento: null,
        [.. documento.Arquivos.Select(static arquivo => new ArquivoDoComprovante(arquivo.HashSha256, arquivo.TamanhoBytes, "PDF"))]);

    /// <summary>Faz o comprovante do envio na convocação do cadastro listar o documento sem arquivo.</summary>
    internal void ListarSemArquivo(CadastroALer cadastro, CenarioDosDocumentosDoCadastro.Envio envio, RegraDeComprovacao regra)
    {
        DocumentoExigido exigencia = regra.DocumentoExigido!;
        DocumentoDoComprovante semArquivo = new(exigencia.Id, exigencia.TipoDocumentoCodigo, exigencia.TipoDocumentoNome,
            exigencia.Obrigatorio, "PENDENTE", OcorrenciaId: null, ConsequenciaDoDescumprimento: null, Arquivos: []);
        IEnumerable<DocumentoDoComprovante> outros = _emitidos.TryGetValue(envio.ComprovanteId, out DocumentosDoComprovanteEmitido? emitido)
            ? emitido.Documentos.Where(documento => documento.ExigenciaId != exigencia.Id)
            : [];

        _emitidos[envio.ComprovanteId] = new(
            envio.ComprovanteId, cadastro.Cadastro.Encaminhamento.ConvocacaoId, envio.Instante, [.. outros, semArquivo]);
    }

    /// <summary>O recurso contra a decisão tomada na chamada do cadastro, aberto com a permissão de julgar.</summary>
    private RecursoAbertoPelaBanca Aberto(CadastroALer cadastro, ConfiguracaoPublicada configuracao)
    {
        EncaminhamentoDaConvocacao encaminhamento = cadastro.Cadastro.Encaminhamento;
        JulgamentoDeRecurso julgamento = JulgamentoDeRecurso.Abrir(Cadastros.Processo.ProcessoId, Cadastros.Processo.InscricaoId,
            DecisaoContestada.Criar(LugarDoRecurso(configuracao), _tipo, alvo: null, encaminhamento.ChamadaId), Instante);

        return new(julgamento, DecisaoDeAcessoDeTeste.Permitida(PermissaoSelecao.RecursosJulgar.Requisito));
    }

    /// <summary>A configuração em que a etapa do cadastro decide, com o recurso que alcança a decisão.</summary>
    private ConfiguracaoPublicada Configuracao() => new HabilitacaoComRecursoDeTeste().PublicarCom(Cadastros.Etapa);

    /// <summary>O resultado publicado contra o qual a pessoa recorreu.</summary>
    private ResultadoRecorrivel Resultado(CadastroALer cadastro, ConfiguracaoPublicada configuracao)
    {
        VersaoConfiguracao versao = RecursoContraAClassificacaoDoPsr.Edital(Cadastros.Processo.ProcessoId, File.ReadAllBytes(
            Path.Join(AppContext.BaseDirectory, "historicos-prd", $"{CenarioDoRecurso.Psr}-publicado-em-producao.envelope.json")));
        AtoDoProcesso ato = RecursoContraAClassificacaoDoPsr.ResultadoPreliminar(
            versao, Guid.CreateVersion7(), new(cadastro.Cadastro.Encaminhamento.ChamadaId, versao.Id, null));
        EnvelopeReidratado envelope = new EnvelopeCodec().Reidratar(versao).Value!;
        FaseCronograma fase = FaseComRecurso(configuracao);
        RecursoContraOResultado recurso = new(
            LugarDoRecurso(configuracao), "Habilitação", fase.RegraRecurso!.Parametros, fase.RegraRecurso.Procedimentos);

        EnvelopeReidratado publicado = new(configuracao, envelope.Dados, envelope.HashDocumento, envelope.FusoHorario,
            envelope.Retificacao, envelope.Conformidade, envelope.DadosDeCatalogo);

        return new(RecursoContraAClassificacaoDoPsr.Prazo(ato, versao), ato, versao, publicado, recurso,
            envelope.Configuracao.Coleta.Formularios[0]);
    }

    private static FaseCronograma FaseComRecurso(ConfiguracaoPublicada configuracao) =>
        configuracao.Cronograma.CronogramaFases.First(static fase => fase.RegraRecurso is not null);

    private static LugarDaDecisao LugarDoRecurso(ConfiguracaoPublicada configuracao) =>
        LugarDaDecisao.DaFase(FaseComRecurso(configuracao).TipoFaseOrigemId);

    private static DesignacaoNaBanca Designacao(CadastroALer cadastro, string conta) => DesignacaoNaBanca.Criar(
        cadastro.Cadastro.Banca.Id, new PessoaDaBanca("emissor", conta), TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, Instante);

    private static ParecerDaBanca Registrar(CadastroALer cadastro, ItensDoCadastro itens, string quem)
    {
        ParecerConferido conferido = TudoAceito(itens);
        ParecerCifrado cifrado = new(Guid.CreateVersion7(), ConteudoCifradoDoParecer.Reidratar([1]),
            [.. conferido.Itens.Select(decisao => new ItemCifradoDoParecer(
                Guid.CreateVersion7(), decisao.Item.ItemId, ComprovanteDe(itens, decisao.Item.ItemId),
                ConteudoCifradoDoParecer.Reidratar([2])))],
            ConteudoCifradoDasMarcacoes.Reidratar([3]));
        DesignacaoNaBanca designacao = Designacao(cadastro, quem);
        AvaliacaoDaConvocacao avaliacao = AvaliacaoDaConvocacao.Do(cadastro.Cadastro.Encaminhamento);
        avaliacao.Atribuir(designacao, new PessoaDaBanca("emissor", "presidencia"), TextoSensivelCifrado.Reidratar([1]), Instante);

        return avaliacao.Concluir(designacao, conferido, cifrado,
            [.. cifrado.Itens.Select(static item => item.ComprovanteId)], ultimoParecer: null, Instante).Value!;
    }

    private static Guid ComprovanteDe(ItensDoCadastro itens, Guid itemId) => itens.Lido.Documentos
        .First(documento => itens.ItemDe(documento) == itemId).Comprovante?.Id ?? Guid.CreateVersion7();

    // O conteúdo da decisão é o que a decifragem devolve; o registro só precisa de um parecer válido com um item por documento.
    private static ParecerConferido TudoAceito(ItensDoCadastro itens)
    {
        Guid favoravel = Guid.CreateVersion7();
        DecisaoInformada[] decisoes =
            [.. itens.Analise.ADecidir.Select(static item => new DecisaoInformada(item.ItemId, "ACEITO", null, null, null, null, null))];

        return ParecerConferido.Conferir(new(favoravel, TextoDoAceite, decisoes, []),
            itens.Analise, [], [new MotivoDoParecer(favoravel, SentidoDoMotivo.Favoravel)], []).Value!;
    }

    private DecisoesDoParecer Decidir(ParecerDaBanca parecer, ItensDoCadastro itens, Guid[] naoAceitos)
    {
        ConteudoDoItemDoParecer[] documentos = [.. parecer.Itens.Select(item =>
        {
            bool aceito = !naoAceitos.Contains(item.ExigenciaId);
            return new ConteudoDoItemDoParecer(item.Id, aceito ? ResultadoDoItemDoParecer.Aceito : ResultadoDoItemDoParecer.NaoAceito,
                aceito ? null : _motivo.Id, aceito ? [] : ["9.14"], aceito ? null : "Não é possível ler a data.",
                ArquivosAnalisados.De(Resumos(itens, item))) { DataDeEmissao = null, DataDeVencimento = null };
        })];

        return new(new(parecer.Id, Deferida: naoAceitos.Length == 0, naoAceitos.Length == 0 ? null : _motivo.Id,
            naoAceitos.Length == 0 ? TextoDoAceite : null), documentos);
    }

    private static string[] Resumos(ItensDoCadastro itens, ItemDoParecer item) => [.. itens.Lido.Documentos
        .Single(documento => documento.Exigencia.Id == item.ExigenciaId && documento.OcorrenciaId == item.OcorrenciaId)
        .Arquivos.Select(static arquivo => arquivo.HashSha256)];

    private ParecerDaBanca Publicar(CadastroALer cadastro, ParecerDaBanca parecer, DecisoesDoParecer decisoes)
    {
        _pareceres[parecer.Id] = (parecer, decisoes);
        Publicar(OrigemDoResultadoDaAvaliacao.Parecer, new(parecer.AvaliacaoId, cadastro.Cadastro.Banca.Id, parecer.Id));
        Encaminhamentos.ListarDaInscricaoNaChamadaAsync(default, default, default)
            .ReturnsForAnyArgs([cadastro.Cadastro.Encaminhamento]);
        LugarDaDecisao lugar = LugarDaDecisao.DaEtapa(Cadastros.Etapa.Id);
        Motivos.ListarDaVersaoPublicadaAsync(default, default, default).ReturnsForAnyArgs(
            [MotivoDeDecisaoDoProcesso.Copiar(Cadastros.Processo.ProcessoId, lugar, _motivo, versaoDeEntrada: 1, justificativa: null)]);
        Cadastros.Verificador.ClearReceivedCalls();

        return parecer;
    }

    private void Publicar(OrigemDoResultadoDaAvaliacao origem, AvaliacaoComParecerPublicado? avaliacao) =>
        Resultados.ListarDoAtoAsync(default, default, default!, default).ReturnsForAnyArgs(
            [new ResultadoPublicadoDaAvaliacao(Guid.CreateVersion7(), Cadastros.Processo.InscricaoId, origem, avaliacao)]);
}
