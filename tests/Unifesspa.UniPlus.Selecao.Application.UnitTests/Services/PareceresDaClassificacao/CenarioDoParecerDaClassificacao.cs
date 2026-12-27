namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PareceresDaClassificacao;

using System.Text;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.ClassificacaoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.DecisaoDaHomologacao;
using Unifesspa.UniPlus.Selecao.Application.Services.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using DocumentoCongelado = Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao.DocumentoCongelado;

/// <summary>
/// Um processo publicado em que a fase e a etapa dela decidem a classificação, com uma banca avaliadora na fase, e um cálculo concluído de
/// nove pessoas: as cinco primeiras com resultado favorável, três eliminadas pelas mesmas causas e a última por outra. Uma décima pessoa não está no cálculo.
/// </summary>
internal sealed class CenarioDoParecerDaClassificacao
{
    internal const string Texto = "texto reservado da banca";
    internal const int Eliminada = 5;
    internal const int EliminadaPorOutraCausa = 8;
    internal const int ForaDoCalculo = 9;
    internal static readonly DateTimeOffset Instante = CenarioDosProdutosPrevistos.Agora;

    private readonly CenarioDosProdutosPrevistos _produtos = new();
    private readonly List<MotivoDeDecisaoDoProcesso> _escolhas = [];

    internal readonly ILeitorDoCalculoDasInscricoes Calculos = Substitute.For<ILeitorDoCalculoDasInscricoes>();
    internal readonly ILeitorDoUltimoCalculoDaClassificacao Ultimos = Substitute.For<ILeitorDoUltimoCalculoDaClassificacao>();
    internal readonly IPareceresDaClassificacaoRepository Pareceres = Substitute.For<IPareceresDaClassificacaoRepository>();
    internal readonly IInscricaoRepository Inscricoes = Substitute.For<IInscricaoRepository>();
    internal readonly IMotivoDeDecisaoDoProcessoRepository Motivos = Substitute.For<IMotivoDeDecisaoDoProcessoRepository>();
    internal readonly IVerificadorDeAcesso Acesso = Substitute.For<IVerificadorDeAcesso>();
    internal readonly ICifradorDeTextoSensivel Cifrador = Substitute.For<ICifradorDeTextoSensivel>();
    internal readonly List<ParecerDaClassificacao> Gravados = [];
    internal readonly Guid[] Pessoas = [.. Enumerable.Range(0, 10).Select(static _ => Guid.CreateVersion7())];

    internal Guid[] NoCalculo => Pessoas[..ForaDoCalculo];
    internal FaseCronograma Fase { get; private set; } = null!;
    internal EtapaProcesso Etapa { get; private set; } = null!;
    internal EtapaProcesso EtapaDeOutraFase { get; private set; } = null!;
    internal AtoAutorizadoDaBanca Ato { get; private set; } = null!;
    internal ConfiguracaoVigente Vigente { get; private set; } = null!;
    internal CalculoDaClassificacao Calculo { get; private set; } = null!;
    internal Guid MotivoFavoravel { get; private set; }
    internal Guid MotivoDesfavoravel { get; private set; }
    internal Guid ProcessoId => _produtos.ProcessoId;
    internal IProcessoSeletivoRepository Processos => _produtos.Processos;
    internal IRegistroCodecsEnvelope Codecs => _produtos.Codecs;

    internal static async Task<CenarioDoParecerDaClassificacao> CriarAsync()
    {
        CenarioDoParecerDaClassificacao cenario = new();
        await cenario.PublicarAsync();
        cenario.OferecerMotivos();
        cenario.Calcular(ResultadosDaClassificacaoDeTeste.ComMaisEliminadas(cenario.NoCalculo, soPelaRedacao: 1));
        cenario.Disponibilizar(cenario.Pessoas);
        cenario.ComVigentes();
        cenario.Decidir(ResultadoDoAcesso.Permitido);
        cenario.CifrarComoTextoInvertido();
        cenario.Pareceres.When(static p => p.Adicionar(Arg.Any<ParecerDaClassificacao>())).Do(c => cenario.Gravados.Add(c.Arg<ParecerDaClassificacao>()));
        return cenario;
    }

    private async Task PublicarAsync()
    {
        BancaRequerida banca = BancasDeTeste.DaFase(TipoDeBanca.AvaliadoraDaClassificacao);
        Fase = CriarFase("CLASSIFICACAO", 1, [banca]);
        Etapa = CriarEtapa("nota", Fase.Codigo);
        EtapaDeOutraFase = CriarEtapa("outra_nota", "RESULTADO_FINAL");
        _produtos.Cronograma([Fase, CriarFase("RESULTADO_FINAL", 2, [])], [Etapa, EtapaDeOutraFase]);
        Vigente = await _produtos.VigenteAsync();
        Ato = AtoAutorizadoDaBanca.DaClassificacao(Vigente, Fase.Id, banca.Id)!;
    }

    private static FaseCronograma CriarFase(string codigo, int ordem, BancaRequerida[] bancas) => FaseCronograma.Criar(
        ChaveLocal.Criar($"fase_{ordem}").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), codigo, OrigemDataFase.NoEdital, agrupaEtapas: true, permitePedidoDeReenvio: false,
            coletaInscricao: false, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(ordem, Inicio: Instante.AddDays(5), Fim: Instante.AddDays(10), UnidadeResponsavel: UnidadesDeTeste.Ceps),
        new PublicacoesDaFase([Resultado(PapelDaPublicacaoPrevista.Definitivo), Resultado(PapelDaPublicacaoPrevista.Preliminar)], RegraRecurso: null, [TipoMotivoDeDecisao.Classificacao.Codigo()]), bancas).Value!;

    private static ProdutoDaFase Resultado(PapelDaPublicacaoPrevista papel) => ProdutoDaFase.Criar("RESULTADO_CLASSIFICACAO", papel);

    private static EtapaProcesso CriarEtapa(string chave, string fase)
    {
        EtapaProcesso etapa = EtapaProcesso.Criar(ChaveLocal.Criar(chave).Value!,
            new IdentificacaoDaEtapa(chave, CaraterEtapa.Classificatoria, TipoEtapaSnapshot.Criar(Guid.CreateVersion7(), "ENEM", "ENEM",
                admitePontuacao: true, admiteEliminacao: true, notaDeOrigemNoEnem: true, exigeCorrecaoIndependente: false).Value!, 1, fase),
            new DeclaracaoDaAvaliacaoDaEtapa(1m, null, null, null, null, null, null)).Value!;
        return etapa.DefinirTiposDeDecisao([TipoMotivoDeDecisao.Classificacao.Codigo()]).IsSuccess
            ? etapa
            : throw new InvalidOperationException("A etapa do teste não aceitou o tipo de decisão.");
    }

    private void OferecerMotivos()
    {
        MotivoFavoravel = Escolher(SentidoDoMotivo.Favoravel, LugarDaDecisao.DaFase(Fase.TipoFaseOrigemId));
        MotivoDesfavoravel = Escolher(SentidoDoMotivo.Desfavoravel, LugarDaDecisao.DaFase(Fase.TipoFaseOrigemId));
        Motivos.ListarDaVersaoPublicadaAsync(ProcessoId, Vigente.NumeroDaVersao, Arg.Any<CancellationToken>()).Returns(_ => _escolhas);
    }

    internal Guid Escolher(SentidoDoMotivo sentido, LugarDaDecisao lugar)
    {
        MotivoDeDecisao origem = MotivoDeDecisao.Criar(new(
            TipoMotivoDeDecisao.Classificacao.Codigo(), $"MOTIVO_{_escolhas.Count}", "Condições do edital conferidas", null, sentido)).Value!;
        _escolhas.Add(MotivoDeDecisaoDoProcesso.Copiar(ProcessoId, lugar, origem, Vigente.NumeroDaVersao, null));
        return origem.Id;
    }

    /// <summary>Registra o cálculo, o deixa ser lido por qualquer pedido e o torna o mais recente do item.</summary>
    internal void Calcular(ClassificacaoCalculada resultado, string? item = null, Guid? versaoId = null)
    {
        Calculo = NovoCalculo(resultado, item, versaoId);
        Calculos.LerAsync(ProcessoId, Calculo.Id, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(Calculo);
        MaisRecente(Calculo.Id, versaoId, situacao: Calculo.Situacao);
    }

    internal CalculoDaClassificacao NovoCalculo(ClassificacaoCalculada resultado, string? item = null, Guid? versaoId = null) =>
        CalculoDaClassificacao.Registrar(
            OcorrenciaDoItemDoEdital.Criar(ProcessoId, item ?? $"fase:{Fase.TipoFaseOrigemId:D}|RESULTADO_CLASSIFICACAO|PRELIMINAR", 1), 1,
            new(versaoId ?? Vigente.VersaoConfiguracaoId, Etapa.Id, new string('b', 64)), resultado, new("conta-ficticia", "Servidora de Teste", Instante));

    internal void MaisRecente(Guid calculoId, Guid? versaoId = null, int? versaoDoCalculo = null,
        SituacaoDoCalculo situacao = SituacaoDoCalculo.Concluido) => Ultimos.LerAsync(Arg.Any<OcorrenciaDoItemDoEdital>(), Arg.Any<CancellationToken>()).Returns(new UltimoCalculoDaClassificacao(calculoId, 1, versaoId ?? Vigente.VersaoConfiguracaoId, situacao, "a", "b", Instante,
            versaoDoCalculo ?? VersaoDoCalculoDaClassificacao.Atual));

    internal void SemCalculo() => Ultimos.LerAsync(Arg.Any<OcorrenciaDoItemDoEdital>(), Arg.Any<CancellationToken>()).Returns((UltimoCalculoDaClassificacao?)null);

    internal void Disponibilizar(params Guid[] inscricoes) =>
        Inscricoes.ObterResumosAsync(ProcessoId, Arg.Any<IReadOnlyList<Guid>>(), Arg.Any<DadosPessoaisLidosNaListagem>(), Arg.Any<CancellationToken>())
            .Returns(c => [.. c.Arg<IReadOnlyList<Guid>>().Distinct().Intersect(inscricoes).Select(InscricoesDaApuracaoTests.Resumo)]);

    internal void ComVigentes(params ParecerVigenteDaClassificacao[] vigentes) =>
        Pareceres.ObterVigentesAsync(Arg.Any<OcorrenciaDoItemDoEdital>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(vigentes.ToDictionary(static vigente => vigente.Parecer.InscricaoId));

    internal ParecerVigenteDaClassificacao ParecerAnterior(CalculoDaClassificacao calculo, int pessoa, string[]? itens = null, string? texto = null, Guid? motivo = null)
    {
        SituacaoDaPessoaNoCalculo situacao = SituacaoDaPessoaNoCalculo.DasPessoas(calculo, [Pessoas[pessoa]]).Single();
        ConteudoDoParecerDaClassificacao conteudo = new(motivo ?? (situacao.Sentido == SentidoDoMotivo.Favoravel ? MotivoFavoravel : MotivoDesfavoravel),
            ItensDoEditalDescumpridos.Criar(itens, "itensDescumpridos").Value!, texto is null ? null : Cifrado(texto));
        return new(ParecerDaClassificacao.Registrar(calculo, situacao, Ato.Vinculos.BancaId, conteudo, new("outra-conta", null, Instante), null),
            calculo.Inscricoes.Single(inscricao => inscricao.InscricaoId == Pessoas[pessoa]));
    }

    internal void Decidir(ResultadoDoAcesso resultado) =>
        Acesso.AvaliarAsync(Arg.Any<PermissionRequirement>(), Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>())
            .Returns(c => DecisaoDeAcessoDeTeste.Tomada(resultado, c.Arg<PermissionRequirement>(), c.Arg<ResourceContext?>()));

    internal static TextoSensivelCifrado Cifrado(string texto) => TextoSensivelCifrado.Reidratar([.. Encoding.UTF8.GetBytes(texto).AsEnumerable().Reverse()]);

    private void CifrarComoTextoInvertido()
    {
        Cifrador.CifrarAsync(Arg.Any<TextoSensivel>(), Arg.Any<CancellationToken>()).Returns(static c => Cifrado(c.Arg<TextoSensivel>().ParaTexto()));
        Cifrador.DecifrarAsync(Arg.Any<TextoSensivelCifrado>(), Arg.Any<CancellationToken>())
            .Returns(static c => TextoSensivel.DeBytes([.. c.Arg<TextoSensivelCifrado>().ParaBytes().AsEnumerable().Reverse()]));
    }

    internal EmissaoDosPareceresDaClassificacao Emissao()
    {
        IUserContext usuario = Substitute.For<IUserContext>();
        usuario.UserId.Returns("conta-da-banca");
        usuario.NomeCompleto.Returns("Avaliadora de Teste");
        ConferenciaDoParecer conferencia = new(Disponibilidade(), ConferenciaDoCalculo(), new(Motivos),
            new(Pareceres, new(new ComparacaoDoParecer(Cifrador))));
        return new(ConferenciaDaVersao(), conferencia, Acesso, new(Cifrador, Pareceres, usuario));
    }

    internal ConferenciaDaVersaoDoAto ConferenciaDaVersao() => new(new(_produtos.Processos, _produtos.Codecs));

    internal DisponibilidadeDasInscricoes Disponibilidade() =>
        new(new(Inscricoes), new(Substitute.For<IComprovanteDaInscricaoRepository>()));

    internal ConferenciaDoCalculoDaBanca ConferenciaDoCalculoDaBanca() => new(Calculos, Ultimos, Ocorrencias());

    internal LeituraDaOcorrenciaDoItem Ocorrencias() => new(
        new LeituraDosCiclosDosItens(_produtos.Atos, new DeclaracoesDeCicloNovoDasVersoes(_produtos.Processos, _produtos.Codecs)));

    internal AtoDoProcesso Publicar(string item) => _produtos.Publicar("RESULTADO_CLASSIFICACAO", null, publicacao:
        PublicacaoDoItemDoEdital.Original(IdentidadeDoItemDoEdital.DaChaveGravada(item), 1, null));

    /// <summary>Acrescenta às versões do processo uma que não se decodifica, sem mudar a versão que o ato da banca confere.</summary>
    internal void TornarAPublicacaoIlegivel()
    {
        VersaoConfiguracao ilegivel = VersaoConfiguracao.Abrir(ProcessoId,
            new DocumentoCongelado([2], CenarioDosProdutosPrevistos.Versao, "canonical-json/sha256@v1", new string('b', 64)),
            Guid.CreateVersion7(), "conta-ficticia", Instante);
        Processos.ObterVersoesAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns([ilegivel]);
        _produtos.Codecs.Reidratar(ilegivel).Returns(
            Result<EnvelopeReidratado>.Failure(new DomainError(ErrosCodecEnvelope.IntegridadeViolada, "Hash diferente.")));
    }

    internal ConferenciaDoCalculoDoParecer ConferenciaDoCalculo() => new(ConferenciaDoCalculoDaBanca());

    internal EmitirPareceresDaClassificacaoCommand Comando(
        int[] pessoas, Guid? motivo = null, string?[]? itens = null, string? texto = null, Guid? calculoId = null, AtoAutorizadoDaBanca? ato = null) =>
        new(ProcessoId, ato ?? Ato, calculoId ?? Calculo.Id, new([.. pessoas.Select(pessoa => Pessoas[pessoa])], motivo ?? MotivoFavoravel, itens, texto));
}
