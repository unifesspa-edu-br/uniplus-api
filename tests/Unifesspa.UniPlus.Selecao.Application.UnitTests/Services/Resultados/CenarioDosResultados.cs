namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Resultados;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Resultados;
using Unifesspa.UniPlus.Selecao.Application.Queries.Resultados;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Resultados;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Os resultados do PSR, com o edital publicado em produção: o resultado final decide a classificação, com preliminar e definitivo,
/// e a homologação das inscrições publica um resultado que não a decide.
/// </summary>
internal sealed class CenarioDosResultados
{
    internal const string Classificacao = "RESULTADO_CLASSIFICACAO";
    internal const string Homologacao = "RESULTADO_HOMOLOGACAO_INSCRICOES";
    internal static readonly DateTimeOffset PublicadoEm = RecursoContraAClassificacaoDoPsr.PublicadoEm;

    private readonly IUserContext _usuario = Substitute.For<IUserContext>();
    private readonly IConsultasDaInscricaoDoDono _inscricoes = Substitute.For<IConsultasDaInscricaoDoDono>();
    private readonly List<AtoDoProcesso> _atos = [];
    private readonly List<PrazoDeRecurso> _prazos = [];
    private readonly EditalAjustadoNoTeste _edital = new();

    public CenarioDosResultados(bool enviada = true)
    {
        Inscricao = enviada
            ? ApoioDaListaDeInscricoes.Enviada(PersonasDeTeste.FernandaDrumond, ProcessoId)
            : ApoioDaListaDeInscricoes.Rascunho(PersonasDeTeste.FernandaDrumond, ProcessoId);
        Versao = NovaVersao();
        Atos.ListarDoProcessoAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns(_atos);
        PrepararAInscricao();
    }

    internal Guid ProcessoId { get; } = Guid.CreateVersion7();

    internal Inscricao Inscricao { get; }

    internal IProcessoSeletivoRepository Processos { get; } = Substitute.For<IProcessoSeletivoRepository>();

    internal IAtoDoProcessoRepository Atos { get; } = Substitute.For<IAtoDoProcessoRepository>();

    internal void AdicionarAto(AtoDoProcesso ato) => _atos.Add(ato);

    internal IResultadoDaPessoaNaClassificacao Calculo { get; } = Substitute.For<IResultadoDaPessoaNaClassificacao>();

    internal IMotivoDeDecisaoDoProcessoRepository Motivos { get; } = Substitute.For<IMotivoDeDecisaoDoProcessoRepository>();

    internal ICifradorDeTextoSensivel Cifrador { get; } = Substitute.For<ICifradorDeTextoSensivel>();

    internal HabilitacaoDaInscricao? Habilitacao { get; set; }

    /// <summary>A versão que vigora em todas as publicações do cenário.</summary>
    internal VersaoConfiguracao Versao { get; }

    internal ConfiguracaoPublicada Configuracao => _edital.Reidratar(Versao).Value!.Configuracao;

    internal EditalAjustadoNoTeste Edital => _edital;

    internal AtoDoProcesso Publicar(string ato, PapelDaPublicacaoPrevista papel, DateTimeOffset em, AtoDoProcesso? substituido = null) =>
        Registrar(ato, em, PublicacaoDoItemDoEdital.Original(Item(ato, papel), substituido is null ? 1 : 2, substituido?.Id), corrigido: null);

    internal AtoDoProcesso Corrigir(AtoDoProcesso original, DateTimeOffset em) =>
        Registrar(original.TipoCodigo, em, publicacao: null, corrigido: original.Id);

    internal PrazoDeRecurso AbrirPrazo(AtoDoProcesso ato)
    {
        PrazoDeRecurso prazo = PrazoDeRecurso.Abrir(ato, Versao.Id, new(ato.PublicadoEm, ato.PublicadoEm.AddHours(6), ato.PublicadoEm.AddDays(2)));
        _prazos.Add(prazo);
        return prazo;
    }

    /// <summary>O cálculo do ato diz como a inscrição ficou no curso da primeira opção.</summary>
    internal void CalculoDiz(AtoDoProcesso ato, SituacaoNoCurso situacao, ParecerDaPessoaNaClassificacao? parecer = null) =>
        CalculoDiz(ato, [NoCurso(situacao)], parecer);

    /// <summary>O cálculo do ato, sobre a versão dada ou a do cenário; sem curso algum, a inscrição não participou dele.</summary>
    internal void CalculoDiz(
        AtoDoProcesso ato,
        IReadOnlyList<ResultadoDaPessoaNoCurso> cursos,
        ParecerDaPessoaNaClassificacao? parecer = null,
        Guid? versaoId = null) =>
        Calculo.ObterAsync(ProcessoId, ato.Id, Inscricao.Id, Arg.Any<CancellationToken>())
            .Returns(new ResultadoDaPessoaNaClassificacao(versaoId ?? Versao.Id, cursos, parecer, null));

    /// <summary>Uma versão publicada do processo, lida como o teste a ajustar.</summary>
    internal VersaoConfiguracao NovaVersao(Func<ConfiguracaoPublicada, ConfiguracaoPublicada>? ajuste = null)
    {
        VersaoConfiguracao versao = RecursoContraAClassificacaoDoPsr.Edital(
            ProcessoId, File.ReadAllBytes(Path.Join(AppContext.BaseDirectory, "historicos-prd", "psr-publicado-em-producao.envelope.json")));
        Processos.ObterVersaoDoProcessoAsync(ProcessoId, versao.Id, Arg.Any<CancellationToken>()).Returns(versao);
        if (ajuste is not null)
        {
            _edital.Ajustar(versao.Id, ajuste);
        }

        return versao;
    }

    /// <summary>Só o instante da publicação lê a versão que vigorava nele; qualquer outro lê a versão atual.</summary>
    internal void RetificarDepoisDaPublicacao(VersaoConfiguracao naPublicacao, VersaoConfiguracao atual)
    {
        Processos.ObterVersaoVigenteAsync(ProcessoId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(atual);
        Processos.ObterVersaoVigenteAsync(ProcessoId, PublicadoEm, Arg.Any<CancellationToken>()).Returns(naPublicacao);
    }

    /// <summary>
    /// Como a inscrição ficou no curso da opção dada, que é o da oferta de mesma posição no edital; a vaga, quando há, é da
    /// primeira modalidade dela.
    /// </summary>
    internal ResultadoDaPessoaNoCurso NoCurso(SituacaoNoCurso situacao, int opcao = 1)
    {
        ConfiguracaoDistribuicaoVagas oferta = Configuracao.Vagas.DistribuicaoVagas[opcao - 1];
        string? modalidade = situacao == SituacaoNoCurso.Classificada ? oferta.Modalidades.First().Codigo : null;

        return new(opcao, oferta.OfertaCursoOrigemId, situacao, modalidade);
    }

    /// <summary>O motivo de classificação que a versão publicada declara na fase dada; devolve o identificador dele no cadastro.</summary>
    internal Guid DeclararMotivo(string fase)
    {
        MotivoDeDecisao origem = MotivoDeDecisao.Criar(new CamposDoMotivo(
            TipoMotivoDeDecisao.Classificacao.Codigo(), "NOTA_ABAIXO_DA_MINIMA", "Nota abaixo da mínima exigida.", null, SentidoDoMotivo.Desfavoravel)).Value!;
        LugarDaDecisao lugar = LugarDaDecisao.DaFase(Fase(Configuracao, fase).TipoFaseOrigemId);
        Motivos.ListarDaVersaoPublicadaAsync(ProcessoId, Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns([MotivoDeDecisaoDoProcesso.Copiar(ProcessoId, lugar, origem, versaoDeEntrada: 1, justificativa: null)]);

        return origem.Id;
    }

    /// <summary>O texto cifrado do parecer, que o cifrador do teste abre como o texto dado.</summary>
    internal TextoSensivelCifrado Cifrar(string texto)
    {
        TextoSensivelCifrado cifrado = TextoSensivelCifrado.Reidratar([1, 2, 3]);
        Cifrador.DecifrarAsync(cifrado, Arg.Any<CancellationToken>()).Returns(TextoSensivel.Criar(texto));
        return cifrado;
    }

    internal static FaseCronograma Fase(ConfiguracaoPublicada configuracao, string codigo) =>
        configuracao.Cronograma.CronogramaFases.Single(fase => fase.Codigo == codigo);

    internal void EntrarComOutraConta() => _usuario.UserId.Returns("outra-conta-ficticia");

    internal Task<Result<IReadOnlyList<ResultadoDaInscricaoDto>>> Consultar()
    {
        IPrazoDeRecursoRepository prazos = Substitute.For<IPrazoDeRecursoRepository>();
        prazos.ListarDoProcessoAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns(_prazos);
        ConfiguracaoVigenteDoProcesso configuracoes = new(Processos, _edital);
        ListaDosResultadosDaInscricao lista = new(
            new LeituraDasPublicacoesDaClassificacao(Atos, configuracoes),
            Habilitacao ?? new HabilitacaoDaInscricao(Substitute.For<IResultadosDasAvaliacoesRepository>(),
                Substitute.For<IPareceresPublicadosDaInscricao>(), Substitute.For<IChamadasPublicadasReader>(),
                new(Substitute.For<IConvocacaoReader>(), Substitute.For<ILeitorDosEnviosDasInscricoes>(), Substitute.For<IComprovanteDaInscricaoRepository>())), Atos, Calculo,
            new MontagemDosDetalhesDoResultado(configuracoes, Motivos, Cifrador), prazos);

        return ListarResultadosDaInscricaoQueryHandler.Handle(new(ProcessoId), new InscricaoDoDono(_inscricoes, _usuario), lista, CancellationToken.None);
    }

    private IdentidadeDoItemDoEdital Item(string ato, PapelDaPublicacaoPrevista papel) =>
        IdentidadeDoItemDoEdital.Dos(Configuracao.Cronograma.CronogramaFases, Configuracao.Avaliacao.Etapas).Values
            .Single(item => item.AtoCodigo == ato && item.Papel == papel);

    private AtoDoProcesso Registrar(string tipo, DateTimeOffset em, PublicacaoDoItemDoEdital? publicacao, Guid? corrigido)
    {
        AtoDoProcesso ato = AtoDoProcesso.Registrar(
            new NovoAtoDoProcesso(
                Guid.CreateVersion7(), ProcessoId, tipo, "Resultado", null, new DateOnly(2027, 1, 26), "Diretor do CEPS", "ceps", "psr-2027",
                Guid.CreateVersion7(), [], publicacao, corrigido, corrigido is null ? null : "Correção de erro material"),
            em).Value!;
        _atos.Add(ato);
        return ato;
    }

    private void PrepararAInscricao()
    {
        _usuario.Cpf.Returns(PersonasDeTeste.FernandaDrumond.Valor);
        _usuario.UserId.Returns(Inscricao.Titular.ContaId);
        _inscricoes.ObterDonoDaAtivaPorProcessoECpfAsync(ProcessoId, Arg.Any<Cpf>(), Arg.Any<CancellationToken>())
            .Returns(new DonoDaInscricao(Inscricao.Id, Inscricao.Titular.ContaId));
        _inscricoes.ObterPorIdECpfEContaAsync(Inscricao.Id, Arg.Any<Cpf>(), Inscricao.Titular.ContaId, Arg.Any<CancellationToken>()).Returns(Inscricao);
        Processos.ObterVersaoVigenteAsync(ProcessoId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(Versao);
    }
}
