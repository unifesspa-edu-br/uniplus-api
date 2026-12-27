namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDoCalculoDaClassificacao;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes.ProcessosDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos.CandidatosDeTeste;

/// <summary>
/// Um processo do ENEM com inscrições encerradas, em que uma fase divulga o resultado da classificação, e o último cálculo desse
/// resultado, que começa concluído, atualizado e com o parecer sobre todas as inscrições. A fase tem uma banca avaliadora da
/// classificação, sem filtro de modalidades. Os dados atuais são os de nenhuma inscrição: a comparação só usa o resumo deles.
/// </summary>
internal sealed class CenarioDoCalculoNaPublicacao
{
    internal static readonly DateTimeOffset Encerradas = CenarioDasEntradasDaClassificacao.Envio.AddDays(31);
    internal static readonly DateTimeOffset EmAndamento = CenarioDasEntradasDaClassificacao.Envio.AddDays(1);
    internal static readonly VagasDeclaradas SemOrdemDeOcupacao = VagasDoCurso(null);

    internal static readonly DadosEdital Edital = DadosEdital.Criar("001/2026",
        CenarioDasEntradasDaClassificacao.Envio, CenarioDasEntradasDaClassificacao.Envio.AddDays(30), Identidade(9200)).Value!;

    private readonly IResolvedorFusoInstitucional _fuso = Substitute.For<IResolvedorFusoInstitucional>();

    internal ILeitorDasInscricoesNoCalculo InscricoesNoCalculo { get; } = Substitute.For<ILeitorDasInscricoesNoCalculo>();
    internal IPareceresDaClassificacaoRepository Pareceres { get; } = Substitute.For<IPareceresDaClassificacaoRepository>();
    internal IComprovanteDaInscricaoRepository Comprovantes { get; } = Substitute.For<IComprovanteDaInscricaoRepository>();
    internal IProcessoSeletivoRepository Processos { get; } = Substitute.For<IProcessoSeletivoRepository>();
    internal IRegistroCodecsEnvelope Codecs { get; } = Substitute.For<IRegistroCodecsEnvelope>();
    internal ILeitorDoUltimoCalculoDaClassificacao Ultimos { get; } = Substitute.For<ILeitorDoUltimoCalculoDaClassificacao>();
    internal AvaliacaoDeclarada Avaliacao { get; set; } = Avaliacao(Corte, Falta);
    internal VagasDeclaradas Vagas { get; set; } =
        VagasDoCurso(OfertasDeTeste.Preenchimento([new("AC", 50)], OfertasDeTeste.NaOrdemDeclarada, OfertasDeTeste.NaHora));
    internal FaseCronograma Fase { get; set; } =
        FaseDoResultado(PapelDaPublicacaoPrevista.Preliminar, TipoMotivoDeDecisao.Classificacao, Banca("banca_um"));
    internal FaseCronograma? OutraFase { get; set; }
    private readonly List<ConferenciaDaBancaDeclarada> _filtros = [];
    private EtapaProcesso? _etapaDoItem;
    internal DateTimeOffset Instante { get; set; } = Encerradas;
    /// <summary>Se a presidência confirmou o fim da importação das notas e nada foi registrado depois.</summary>
    internal bool ImportacaoConfirmada { get; set; } = true;

    /// <summary>O nome e o identificador do processo na versão; a conferência da publicação não precisa deles.</summary>
    internal string? NomeDoProcesso { get; set; }
    internal IdentificadorLegivel? Identificador { get; set; }
    internal ConfiguracaoDivulgacao? Divulgacao { get; set; }
    internal int CorrecoesPorAplicar { get; set; }
    internal UltimoCalculoDaClassificacao Ultimo { get; private set; } = null!;

    internal OcorrenciaDoItemDoEdital Item => OcorrenciaDoItemDoEdital.Criar(
        Processo, ProjecaoDosProdutosPrevistos.ProdutoDeclarado(Configuracao(), ProdutoId)!.Item.Chave, 1);

    internal CenarioDoCalculoNaPublicacao()
    {
        Processos.ObterVersoesAsync(Processo, Arg.Any<CancellationToken>()).Returns([]);
        ComFuso(Result<TimeZoneInfo>.Success(TimeZoneInfo.Utc));
        ComUltimo(Registrar(Concluida(), numero: 2));
    }

    internal static BancaRequerida Banca(string chave) =>
        BancasDeTeste.DaFase(TipoDeBanca.AvaliadoraDaClassificacao, ChaveLocal.Criar(chave).Value!);

    /// <summary>Troca a fase do resultado. Vem antes de <see cref="ComUltimo(CalculoDaClassificacao)"/>, porque o item é o da fase.</summary>
    internal void ComFase(PapelDaPublicacaoPrevista papel, params BancaRequerida[] bancas) =>
        Fase = FaseDoResultado(papel, TipoMotivoDeDecisao.Classificacao, bancas);

    /// <summary>
    /// Passa o resultado preliminar e a banca para a etapa do ENEM, da mesma fase, que fica sem banca. Vem antes de
    /// <see cref="ComUltimo(CalculoDaClassificacao)"/>, porque o item passa a ser o da etapa.
    /// </summary>
    internal void ComItemNaEtapa()
    {
        ComFase(PapelDaPublicacaoPrevista.Preliminar);
        _etapaDoItem = Etapa("NOTA_ENEM", doEnem: true, faseCodigo: Fase.Codigo);
        _etapaDoItem.DefinirTiposDeDecisao([TipoMotivoDeDecisao.Classificacao.Codigo()]);
        _etapaDoItem.DefinirProdutos([ProdutoDaEtapa.Criar("RESULTADO_CLASSIFICACAO", PapelDaPublicacaoPrevista.Preliminar)]);
        _etapaDoItem.DefinirBancas([BancasDeTeste.DaEtapa(TipoDeBanca.AvaliadoraDaClassificacao)]);
        Avaliacao = Avaliacao(Declaracao with { RegrasEliminacao = [Corte, Falta] }, [_etapaDoItem], PorAreas(), PorIdade());
    }

    internal void ComFiltro(BancaRequerida banca, params string[] modalidades) => _filtros.Add(new(
        banca.Chave, [.. modalidades.Select(static codigo => ModalidadeDaConvocacaoCopiada.Criar(codigo, Guid.CreateVersion7()))], []));

    internal void ComModalidades(Func<Guid, string> modalidadeDaInscricao) =>
        Comprovantes.ObterModalidadesDoComprovanteMaisRecenteAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(chamada => chamada.Arg<IReadOnlyCollection<Guid>>().ToDictionary(
                static id => id, id => new CodigosDeModalidadeDaInscricao([modalidadeDaInscricao(id)], [])));

    /// <summary>Torna o cálculo o último do item, lido com os mesmos dados de agora.</summary>
    internal void ComUltimo(CalculoDaClassificacao calculo)
    {
        ComUltimo(new UltimoCalculoDaClassificacao(calculo.Id, calculo.NumeroDoCalculo, Versao, calculo.Situacao,
            ResumoDasEntradas.De(Versao, []), calculo.ResumoDoResultado, calculo.CalculadoEm, VersaoDoCalculoDaClassificacao.Atual));
        InscricoesNoCalculo.ListarAsync(calculo.Id, null, Arg.Any<CancellationToken>())
            .Returns([.. calculo.Inscricoes.Select(static inscricao => new InscricaoComCausas(inscricao, new HashSet<CausaDaEliminacao>()))]);
        ComParecerSobre(calculo.Inscricoes);
    }

    /// <summary>Deixa com parecer só estas inscrições, cada uma no cálculo a que pertence.</summary>
    internal void ComParecerSobre(IEnumerable<InscricaoNoCalculo> avaliadas) =>
        Pareceres.ListarAvaliadasAsync(Item, null, Arg.Any<CancellationToken>()).Returns(avaliadas.ToDictionary(static i => i.InscricaoId));

    internal void ComUltimo(UltimoCalculoDaClassificacao ultimo)
    {
        Ultimo = ultimo;
        Ultimos.LerAsync(Item, Arg.Any<CancellationToken>()).Returns(ultimo);
    }

    internal void SemCalculo() => Ultimos.LerAsync(Item, Arg.Any<CancellationToken>()).Returns((UltimoCalculoDaClassificacao?)null);

    internal void ComFuso(Result<TimeZoneInfo> fuso) => _fuso.Resolver().Returns(fuso);

    internal Guid ProdutoId => _etapaDoItem?.Produtos.Single().Id ?? Fase.Produtos.Single().Id;

    internal ConfiguracaoVigente Vigente() => new(Versao, 1, Configuracao(), Edital,
        new Dictionary<string, TipoDeAtoCongelado>(), new Dictionary<string, DadoDerivadoCongelado>(), null!);

    internal ItemDeclaradoPelaVersaoVigente Declarado()
    {
        ConfiguracaoVigente vigente = Vigente();
        return new(vigente, ProjecaoDosProdutosPrevistos.ProdutoDeclarado(vigente.Configuracao, ProdutoId)!, new(CadeiasDosProdutosPrevistos.De([]), []));
    }

    internal ConferenciaDoCalculoNaPublicacao Conferencia() => new(DoUltimoCalculo());

    internal ConferenciaDoUltimoCalculo DoUltimoCalculo()
    {
        ILeitorDasCorrecoesDoRecurso correcoes = Substitute.For<ILeitorDasCorrecoesDoRecurso>();
        correcoes.ContarPorAplicarAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(_ => CorrecoesPorAplicar);
        return new(Ultimos, new(new(Entradas(), Notas(), Confirmacao(), _fuso, correcoes)), new(InscricoesNoCalculo, Pareceres), new(Comprovantes));
    }

    // A apuração da nota do ENEM exige o grupo de áreas do curso.
    private static VagasDeclaradas VagasDoCurso(PreenchimentoDasVagas? preenchimento) => new(
        [ConfiguracaoDistribuicaoVagas.Criar(CursoA, DistribuicaoDeVagasDeTeste.FixadaNoEdital(DistribuicaoDeVagasDeTeste.Fixada("AC", 50)),
            new DadosDaOfertaNoCadastro { GrupoAreaEnem = ("SAUDE_E_BIOLOGICAS", "Saúde e Biológicas"), OfertaCurso = OfertaCursoDeTeste.Medicina }).Value!],
        new(1, false), false, null, null, null, preenchimento);

    internal ConfiguracaoPublicada Configuracao()
    {
        FaseCronograma inscricao = FormularioDeTeste.FaseDeInscricao(1);
        FormularioProcesso formulario = FormularioProcesso.Criar(FormularioDeTeste.DeclaradoNoPapel(PapelDoFormularioDeTeste.Inscricao, inscricao.Id),
            CronogramaDoProcesso.Do([inscricao]), null, FormularioDeTeste.Paginas()).Value!;
        FaseCronograma[] fases = OutraFase is null ? [inscricao, Fase] : [inscricao, Fase, OutraFase];
        return new(new(ConfiguracaoPublicadaDeTeste.Localidade, null, fases, new(_filtros)), Avaliacao, Vagas,
            new([], []), new([], [], [formulario], [], [], [], null), new(Divulgacao, null), Identificador)
        { Nome = NomeDoProcesso };
    }

    private LeituraDasEntradasDaClassificacao Entradas()
    {
        ILeitorDasInscricoesParticipantes participantes = Substitute.For<ILeitorDasInscricoesParticipantes>();
        participantes.LerAsync(Processo, Arg.Any<CancellationToken>()).Returns([]);
        return new(participantes, new(new(Processos, Codecs), Substitute.For<ILeitorDasRespostasDasInscricoes>(), new(Processos, Codecs), _fuso),
            Substitute.For<IComprovanteDaInscricaoRepository>());
    }

    private LeituraDaConfirmacaoDaImportacaoDasNotas Confirmacao()
    {
        IConfirmacoesDaImportacaoDasNotasRepository confirmacoes = Substitute.For<IConfirmacoesDaImportacaoDasNotasRepository>();
        ConfirmacaoDaImportacaoDasNotas? confirmacao = ImportacaoConfirmada
            ? ConfirmacaoDaImportacaoDasNotas.Registrar(Processo, Guid.CreateVersion7(),
                new(Guid.CreateVersion7(), Versao, Guid.CreateVersion7()), new("conta-ficticia", null, Encerradas), resumoDasEntradas: null)
            : null;
        confirmacoes.ObterUltimaDaEtapaAsync(default, default, default).ReturnsForAnyArgs(confirmacao);
        ILeitorDosDadosAtuaisDaImportacaoDasNotas dados = Substitute.For<ILeitorDosDadosAtuaisDaImportacaoDasNotas>();
        dados.LerAsync(default, default, default, default).ReturnsForAnyArgs(
            new DadosAtuaisDaImportacaoDasNotas(null, null, null, CenarioDasEntradasDaClassificacao.Envio.AddDays(30)));
        return new(confirmacoes, dados);
    }

    private static LeituraDasNotasDaClassificacao Notas()
    {
        ILeitorDaEvidenciaDoRetornoDoInep retornos = Substitute.For<ILeitorDaEvidenciaDoRetornoDoInep>();
        retornos.LerAsync(Arg.Any<PedidoDaEvidenciaDoRetornoDoInep>(), Arg.Any<CancellationToken>()).Returns([]);
        IAvaliacoesDaEtapaReader avaliacoes = Substitute.For<IAvaliacoesDaEtapaReader>();
        avaliacoes.ListarAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(new AvaliacoesDaEtapaLidas([], []));
        ILeitorDosConflitosDoRetornoDoInep conflitos = Substitute.For<ILeitorDosConflitosDoRetornoDoInep>();
        return new(retornos, new(avaliacoes, conflitos));
    }
}
