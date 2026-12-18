namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Governance.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.FasesDoCronogramaDeTeste;

/// <summary>
/// Um processo e os cadastros de Configuração e de Publicações que o handler do cronograma consulta.
/// Os testes descrevem o que o cadastro tem; a chamada ao handler fica toda aqui, de modo que uma mudança
/// de assinatura dele se faz num lugar só.
/// </summary>
internal sealed class CenarioDoCronogramaDeFases
{
    private CenarioDoCronogramaDeFases(ProcessoSeletivo processo)
    {
        Processo = processo;
        Repository = RepositorioQueDevolve(processo);
        PrecedenciaFaseReader = PrecedenciasDeTeste.SemArestas();
        DadoCandidatoReader.ListarAsync(Arg.Any<CancellationToken>()).Returns((IReadOnlyList<DadoCandidatoView>)[]);
    }

    public ProcessoSeletivo Processo { get; }

    public IProcessoSeletivoRepository Repository { get; }

    public ITipoFaseReader TipoFaseReader { get; } = Substitute.For<ITipoFaseReader>();

    public IResolvedorDaUnidadeResponsavel UnidadeResponsavel { get; } = Substitute.For<IResolvedorDaUnidadeResponsavel>();

    public ITipoBancaReader TipoBancaReader { get; } = Substitute.For<ITipoBancaReader>();

    public ICategoriaDocumentoReader CategoriaDocumentoReader { get; } = Substitute.For<ICategoriaDocumentoReader>();

    public IPrecedenciaFaseReader PrecedenciaFaseReader { get; private set; }

    public IRegraCatalogoReader RegraCatalogoReader { get; } = Substitute.For<IRegraCatalogoReader>();

    public IDadoCandidatoReader DadoCandidatoReader { get; } = Substitute.For<IDadoCandidatoReader>();

    public IAssinanteReader Assinantes { get; } = SemAssinantesNoCadastro();

    public IUnidadeReader Unidades { get; } = Substitute.For<IUnidadeReader>();

    public IModalidadeReader Modalidades { get; } = CadastrosVivos.Modalidades();

    public ITipoAtoPublicadoReader TipoAtoPublicadoReader { get; } = Substitute.For<ITipoAtoPublicadoReader>();

    public IRegistroCodecsEnvelope Codecs { get; } = Substitute.For<IRegistroCodecsEnvelope>();

    public IUnitOfWork UnitOfWork { get; } = Substitute.For<IUnitOfWork>();

    public IMotivoDeDecisaoDoProcessoRepository MotivosEscolhidos { get; } = MotivoDeTeste.SemEscolha();

    public static CenarioDoCronogramaDeFases EmRascunho() => Para(NovoProcessoEmRascunho());

    public static ProcessoSeletivo NovoProcessoEmRascunho() =>
        ProcessoSeletivo.Criar(
            "PS", TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.ImportacaoExterna, Guid.NewGuid(),
            UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!,
            LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!,
            IdentificadoresDeTeste.Novo());

    public static CenarioDoCronogramaDeFases Para(ProcessoSeletivo processo) => new(processo);

    /// <summary>O repositório não encontra o processo do comando.</summary>
    public CenarioDoCronogramaDeFases SemOProcessoNoRepositorio()
    {
        Repository.ObterParaMutacaoAsync(Processo.Id, Arg.Any<CancellationToken>()).Returns((ProcessoSeletivo?)null);
        return this;
    }

    /// <summary>
    /// Cadastra o tipo de fase no cadastro de Configuração e devolve a entrada de fase do corpo da requisição que a
    /// referencia.
    /// </summary>
    public FaseCronogramaInput CadastrarFase(TipoFaseView fase)
    {
        TipoFaseReader.ObterPorIdAsync(fase.Id, Arg.Any<CancellationToken>()).Returns(fase);
        return EntradaDaFase(fase.Id);
    }

    public CenarioDoCronogramaDeFases ComTipoDeAto(TipoAtoPublicadoView tipo)
    {
        TipoAtoPublicadoReader.ObterVigenteAsync(tipo.Codigo, Arg.Any<DateOnly>(), Arg.Any<CancellationToken>()).Returns(tipo);
        return this;
    }

    public CenarioDoCronogramaDeFases SemVersaoVigenteDoTipoDeAto(string codigo)
    {
        TipoAtoPublicadoReader.ObterVigenteAsync(codigo, Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns((TipoAtoPublicadoView?)null);
        return this;
    }

    /// <summary>O catálogo de dados do candidato passa a ser o dado.</summary>
    public CenarioDoCronogramaDeFases ComDadosNoCatalogo(params DadoCandidatoView[] dados)
    {
        DadoCandidatoReader.ListarAsync(Arg.Any<CancellationToken>()).Returns((IReadOnlyList<DadoCandidatoView>)dados);
        return this;
    }

    public CenarioDoCronogramaDeFases ComRegraNoCatalogo(RegraCatalogo regra)
    {
        RegraCatalogoReader.ObterAsync(regra.Codigo, regra.Versao, Arg.Any<CancellationToken>()).Returns(regra);
        return this;
    }

    public TimeProvider Relogio { get; set; } = TimeProvider.System;

    public IResolvedorFusoInstitucional Fuso { get; set; } = new ResolvedorFusoDeTeste();

    public CenarioDoCronogramaDeFases ComUnidadeNoCadastro(UnidadeResponsavelSnapshot unidade)
    {
        UnidadeResponsavel.ResolverAsync(unidade.OrigemId, Arg.Any<CancellationToken>()).Returns(unidade);
        return this;
    }

    /// <summary>O cadastro de assinantes passa a ter as pessoas dos códigos dados, ativas e com aceite vigente.</summary>
    public CenarioDoCronogramaDeFases ComAssinantesNoCadastro(params string[] codigos)
    {
        Assinantes.ListarPorCodigosAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>()).Returns(chamada =>
            (IReadOnlyList<AssinanteView>)[.. chamada.Arg<IReadOnlyCollection<string>>().Where(codigos.Contains)
                .Select(codigo => new AssinanteView(codigo, "Pessoa fictícia", UnidadesDeTeste.Cga.OrigemId, true, true))]);
        return this;
    }

    /// <summary>O cadastro de assinantes tem a pessoa do código dado, mas inativa e sem aceite vigente.</summary>
    public CenarioDoCronogramaDeFases ComAssinanteInativoNoCadastro(string codigo)
    {
        Assinantes.ListarPorCodigosAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<AssinanteView>)[new AssinanteView(codigo, "Pessoa fictícia", UnidadesDeTeste.Cga.OrigemId, false, false)]);
        return this;
    }

    public CenarioDoCronogramaDeFases SemAUnidadeNoCadastro(Guid unidadeId)
    {
        UnidadeResponsavel.ResolverAsync(unidadeId, Arg.Any<CancellationToken>()).Returns((UnidadeResponsavelSnapshot?)null);
        return this;
    }

    /// <summary>O processo já tem uma versão publicada que congelou a classificação dos tipos de ato dados.</summary>
    public CenarioDoCronogramaDeFases ComVersaoPublicadaQueCongelou(params TipoDeAtoCongelado[] congelados)
    {
        VersaoPublicadaDeTeste.Publicar(Processo, Repository, Codecs, congelados);
        return this;
    }

    /// <summary>A versão publicada que o codec não consegue ler.</summary>
    public CenarioDoCronogramaDeFases ComVersaoPublicadaIlegivel(DomainError falhaDoCodec)
    {
        VersaoPublicadaDeTeste.PublicarIlegivel(Processo, Repository, Codecs, falhaDoCodec);
        return this;
    }

    /// <summary>
    /// Como <see cref="ComVersaoPublicadaQueCongelou"/>, com a configuração vinda de outro processo: a fase é
    /// reconciliada no lugar, e a configuração publicada tem de sobreviver à edição do processo vivo.
    /// </summary>
    public CenarioDoCronogramaDeFases ComVersaoPublicadaDeOutroProcesso(ProcessoSeletivo processoPublicado, params TipoDeAtoCongelado[] congelados)
    {
        VersaoPublicadaDeTeste.Publicar(Processo, processoPublicado, Repository, Codecs, congelados);
        return this;
    }

    /// <summary>O cadastro de precedência entre fases passa a ter as relações dadas.</summary>
    public CenarioDoCronogramaDeFases ComPrecedencias(params (string Antecessora, string Sucessora, bool PermiteSobreposicao)[] arestas)
    {
        PrecedenciaFaseReader = PrecedenciasDeTeste.Com(arestas);
        return this;
    }

    public Task<Result> DefinirFasesAsync(params FaseCronogramaInput[] fases) =>
        DefinirAsync(new DefinirCronogramaFasesCommand(Processo.Id, fases));

    public async Task DefinirFasesAceitasAsync(params FaseCronogramaInput[] fases)
    {
        Result resultado = await DefinirFasesAsync(fases);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
    }

    public string[] ChavesDasBancasQuePublicam() =>
        [.. Processo.CronogramaFases.Single().Produtos.Single().BancasQuePublicam.Select(static banca => banca.Chave.Valor)];

    /// <summary>Grava as fases noutro processo, consultando os mesmos cadastros.</summary>
    public Task<Result> DefinirEmOutroProcessoAsync(ProcessoSeletivo outro, params FaseCronogramaInput[] fases) =>
        ChamarHandlerAsync(
            new DefinirCronogramaFasesCommand(outro.Id, fases),
            RepositorioQueDevolve(outro));

    public Task<Result> DefinirAsync(DefinirCronogramaFasesCommand command) =>
        ChamarHandlerAsync(command, Repository);

    private async Task<Result> ChamarHandlerAsync(DefinirCronogramaFasesCommand command, IProcessoSeletivoRepository repositorio)
    {
        Result resultado = await DefinirCronogramaFasesCommandHandler.Handle(
            command, repositorio, DefinicaoSobre(repositorio), UnitOfWork, new LeituraDoInstanteDoComando(Relogio, Fuso), CancellationToken.None);
        return resultado;
    }

    private DefinicaoDoCronogramaDeFases DefinicaoSobre(IProcessoSeletivoRepository repositorio) => new(
        new MontagemDasFases(TipoFaseReader, UnidadeResponsavel, TipoBancaReader, CategoriaDocumentoReader, RegraCatalogoReader, DadoCandidatoReader, Modalidades),
        new LeituraDasPrecedenciasDosCadastros(PrecedenciaFaseReader), TipoAtoPublicadoReader, repositorio, Codecs, new MotivosDosLugaresQueSaem(MotivosEscolhidos),
        new ConferenciaDosAssinantesDoCronograma(new LeituraDosAssinantesDaConfiguracao(Assinantes, Unidades)));

    private static IAssinanteReader SemAssinantesNoCadastro()
    {
        IAssinanteReader leitor = Substitute.For<IAssinanteReader>();
        leitor.ListarPorCodigosAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>()).Returns((IReadOnlyList<AssinanteView>)[]);
        return leitor;
    }

    private static IProcessoSeletivoRepository RepositorioQueDevolve(ProcessoSeletivo processo)
    {
        IProcessoSeletivoRepository repository = Substitute.For<IProcessoSeletivoRepository>();
        repository.ObterParaMutacaoAsync(processo.Id, Arg.Any<CancellationToken>()).Returns(processo);

        return repository;
    }
}
