namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Portarias;

using System.Text.Json;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Storage;
using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Commands.Portarias;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Queries.Portarias;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.ContasPorCpf;
using Unifesspa.UniPlus.Selecao.Application.Services.Portarias;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Chaves;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal sealed class CenarioDaConsultaPorPortaria
{
    public const string CpfFicticio = "529.982.247-25";
    private static readonly PessoaDaBanca Autora = new("https://idp.exemplo/realms/unifesspa", "diogo.souza");

    public Guid Processo { get; } = Guid.NewGuid();
    public Guid Analise { get; private set; }
    public Guid AnaliseDaFase => AcessoAsPortarias.DaConfiguracao(_declarada).First(a => a.EtapaId is null).AnaliseId;
    public PortariaDeDesignacao Portaria { get; private set; } = null!;
    public IVerificadorDeAcesso Verificador { get; } = Substitute.For<IVerificadorDeAcesso>();
    public IRegistroDaConsultaDeConta Registro { get; } = Substitute.For<IRegistroDaConsultaDeConta>();
    public IContasPorCpf Contas { get; } = Substitute.For<IContasPorCpf>();
    public IPortariaDeDesignacaoRepository Portarias { get; } = Substitute.For<IPortariaDeDesignacaoRepository>();
    public ITermoAssinadoDaBancaRepository Termos { get; } = Substitute.For<ITermoAssinadoDaBancaRepository>();
    public bool PodeDesignar { get; set; } = true;
    public Guid UnidadeDaFase { get; } = Guid.NewGuid();
    public Guid UnidadeDaEtapa { get; } = Guid.NewGuid();
    public Guid? UnidadePermitida { get; set; }
    public bool SemUnidadeDaFase { get; set; }
    public bool SemUnidadeDaEtapa { get; set; }
    public int LeiturasDoCorpo { get; private set; }
    public ILimiteDeConsultasDeConta Limite { get; } = Substitute.For<ILimiteDeConsultasDeConta>();
    public DecisaoDeAcesso? DecisaoForcada { get; set; }

    /// <summary>A falha que a leitura do corpo lança, no lugar de entregar os bytes.</summary>
    public Exception? FalhaDaLeituraDoCorpo { get; set; }

    /// <summary>As chamadas às portas, na ordem, depois de <see cref="AnotarAsChamadas"/>; a leitura do corpo entra sempre.</summary>
    public List<string> Chamadas { get; } = [];
    public IContatoDaPessoaNoProcessoRepository Contatos { get; } = Substitute.For<IContatoDaPessoaNoProcessoRepository>();
    public IUnitOfWork Unidade { get; } = Substitute.For<IUnitOfWork>();
    public IArmazenamentoDosTermosDaBanca Armazenamento { get; } = Substitute.For<IArmazenamentoDosTermosDaBanca>();
    public bool PodeVerDocumento { get; set; } = true;
    public TrocarTermoDaPessoaCommandHandler TrocaDeTermo { get; private set; } = null!;
    public AlterarContatoDaPessoaCommandHandler AlteracaoDeContato { get; private set; } = null!;
    public AtualizarEmailInstitucionalDaPessoaCommandHandler AtualizacaoDeEmail { get; private set; } = null!;

    /// <summary>As dependências concretas dos três tratadores do limite, para o teste pelo barramento.</summary>
    public AcessoAsPortarias Acesso { get; private set; } = null!;
    public AcessoDaConsultaPorPortaria DecisaoDaConsulta { get; private set; } = null!;
    public BuscaDeContaRegistrada Busca { get; private set; } = null!;
    public TermoAproveitavel Aproveitavel { get; private set; } = null!;
    public BuscaDaPessoaAIncluir BuscaDaPessoa { get; private set; } = null!;
    public ConferenciaDaInclusao Conferencia { get; private set; } = null!;
    public GravacaoDaInclusao Gravacao { get; private set; } = null!;
    public GravacaoDoContatoDaPessoa GravacaoDoContato { get; private set; } = null!;
    public BancasDasPessoasDaPortaria BancasDasPessoas { get; private set; } = null!;
    public IDominiosInstitucionais Dominios { get; private set; } = null!;
    public ObterTermoDaPessoaQueryHandler LeituraDoTermo { get; private set; } = null!;
    public IniciarEnvioDoTermoCommandHandler EnvioDoTermo { get; private set; } = null!;
    public IAtuacoesDaPessoaNasBancas Atuacoes { get; } = Substitute.For<IAtuacoesDaPessoaNasBancas>();
    public ICadastroDaBancaRepository Cadastros { get; } = Substitute.For<ICadastroDaBancaRepository>();
    public RetirarPessoaDaPortariaCommandHandler Retirada { get; private set; } = null!;
    public ObterPortariaQueryHandler Detalhe { get; private set; } = null!;
    private ConfiguracaoPublicada _declarada = null!;
    private bool _bancaDaEtapa;
    private Guid _faseDaEtapa;
    private ConsultarContaParaPortariaQueryHandler? _handler;
    private IncluirPessoaNaPortariaCommandHandler? _inclusao;

    public static CenarioDaConsultaPorPortaria Criar(bool bancaDaEtapa = false)
    {
        CenarioDaConsultaPorPortaria c = new() { _bancaDaEtapa = bancaDaEtapa };
        c.Montar();
        return c;
    }

    public Task<Result<Application.DTOs.ContaParaPortariaDto>> ConsultarAsync(string? cpf = CpfFicticio) =>
        ConsultarComCorpoAsync(JsonSerializer.SerializeToUtf8Bytes(new { cpf }));

    public Task<Result<Application.DTOs.ContaParaPortariaDto>> ConsultarComCorpoAsync(ReadOnlyMemory<byte> corpo) =>
        _handler!.Handle(Consulta(corpo), CancellationToken.None);

    public ConsultarContaParaPortariaQuery Consulta(ReadOnlyMemory<byte> corpo) => new(Processo, Portaria.Id, _ =>
    {
        LeiturasDoCorpo++;
        Chamadas.Add("corpo.ler");

        return FalhaDaLeituraDoCorpo is null ? Task.FromResult(corpo) : Task.FromException<ReadOnlyMemory<byte>>(FalhaDaLeituraDoCorpo);
    });

    /// <summary>Passa a anotar, numa só lista e na ordem, as chamadas às portas do fluxo.</summary>
    public void AnotarAsChamadas()
    {
        Verificador.When(v => v.AvaliarAsync(Arg.Any<PermissionRequirement>(), Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>()))
            .Do(_ => Chamadas.Add("permissao.avaliar"));
        Limite.When(l => l.ReservarAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())).Do(_ => Chamadas.Add("limite.reservar"));
        Registro.When(r => r.RegistrarInicioAsync(Arg.Any<RegistroDecisaoAcesso>(), Arg.Any<CancellationToken>())).Do(_ => Chamadas.Add("registro.inicio"));
        Contas.When(k => k.ObterAsync(Arg.Any<Cpf>(), Arg.Any<CancellationToken>())).Do(_ => Chamadas.Add("keycloak.obter"));
        Registro.When(r => r.RegistrarFinalAsync(Arg.Any<RegistroDecisaoAcesso>(), Arg.Any<SituacaoDaBuscaDeConta>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>()))
            .Do(chamada => Chamadas.Add($"registro.final:{chamada.ArgAt<SituacaoDaBuscaDeConta>(1)}"));
    }

    public Task<(Result<Application.DTOs.PessoaIncluidaDto> Resposta, IEnumerable<object> Mensagens)> IncluirAsync(
        string cpf = CpfFicticio, string telefone = "(94) 99999-0000", TermoEnviadoNaInclusao? termo = null) =>
        _inclusao!.Handle(
            new(Processo, Portaria.Id, new(cpf, telefone, "maria@exemplo.test", termo)), CancellationToken.None);

    /// <summary>O arquivo já aberto para envio nesta portaria, ainda sem pessoa.</summary>
    public TermoEnviadoNaInclusao ComTermoAberto()
    {
        TermoAssinadoDaBanca termo = TermoAssinadoDaBanca
            .IniciarPendente(new(Processo, Portaria.Id, 100, DateTimeOffset.UtcNow.AddHours(1), Autora)).Value!;
        Termos.ObterParaMutacaoAsync(termo.Id, Arg.Any<CancellationToken>()).Returns(termo);

        return new(termo.Id, "etiqueta");
    }

    /// <summary>Uma pessoa que já consta na portaria, com o termo na situação informada.</summary>
    public PessoaDaPortaria ComPessoa(SituacaoDoArquivoDoCandidato situacao)
    {
        DateTimeOffset agora = DateTimeOffset.UtcNow;
        PessoaDaBanca pessoa = new(Autora.Emissor, "conta-da-pessoa", "Maria de Souza");
        TermoAssinadoDaBanca termo = TermoAssinadoDaBanca.IniciarPendente(new(Processo, Portaria.Id, 100, agora.AddHours(1), Autora)).Value!;
        termo.EnviarParaVerificacao(Portaria.Id, pessoa, "etiqueta", agora);
        Concluir(termo, situacao, agora);

        Termos.ObterAsync(termo.Id, Arg.Any<CancellationToken>()).Returns(termo);
        Termos.ObterParaMutacaoAsync(termo.Id, Arg.Any<CancellationToken>()).Returns(termo);
        Termos.ListarAsync(default!, default).ReturnsForAnyArgs([termo]);
        return Portaria.Incluir(new(pessoa, termo.Id, Analise, Autora, agora)).Value!;
    }

    /// <summary>A pessoa designada na banca da análise, por uma portaria.</summary>
    public void EmBanca(PessoaDaPortaria pessoa, Guid portariaId, bool emMontagem = false) =>
        Atuacoes.ListarDesignacoesAtuaisAsync(default, default!, default!, default, default).ReturnsForAnyArgs([
            new DesignacaoAtualDaPessoa(pessoa.Pessoa.Emissor, pessoa.Pessoa.ContaId, Analise, portariaId,
                TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, emMontagem),
        ]);

    public void ComABancaEncerrada()
    {
        IdentidadeDaBanca identidade = IdentidadesDasBancasDeTeste.Declaradas(_declarada, Processo).Single(banca => banca.Id == Analise);
        CadastroDaBanca cadastro = CadastroDaBanca.AbrirParaDeclarada(identidade);
        cadastro.Encerrar(Autora, DateTimeOffset.UtcNow);
        Cadastros.ListarParaLeituraAsync(default, default!, default).ReturnsForAnyArgs(
            new Dictionary<Guid, CadastroNaRevisao> { [Analise] = new(cadastro, new(1)) });
    }

    /// <summary>O que outro pedido faz entre a autorização e a trava: a pessoa passa a constar por outra análise.</summary>
    public void MudarDeAnalise(PessoaDaPortaria pessoa)
    {
        Guid outra = Guid.NewGuid();
        RestricoesDaAlteracao troca = new(false, new HashSet<Guid>(), new Dictionary<Guid, Guid> { [pessoa.AnaliseId] = outra });
        _ = Portaria.Alterar(new(Portaria.Numero, Portaria.Data, [outra]), troca, DateOnly.FromDateTime(DateTime.UtcNow));
    }

    public void MudarDeAnaliseNaTrava(PessoaDaPortaria pessoa) =>
        Portarias.ObterParaAlteracaoAsync(default, default, default).ReturnsForAnyArgs(_ =>
        {
            MudarDeAnalise(pessoa);
            return Portaria;
        });

    private static void Concluir(TermoAssinadoDaBanca termo, SituacaoDoArquivoDoCandidato situacao, DateTimeOffset agora)
    {
        if (situacao == SituacaoDoArquivoDoCandidato.Verificado)
        {
            termo.RegistrarVerificado(100, new string('a', 64), agora, termo.ChaveDefinitivaPrevista);
        }
        else if (situacao == SituacaoDoArquivoDoCandidato.Recusado)
        {
            termo.RegistrarRecusa(Enum.GetValues<MotivoDeRecusaDoArquivo>()[0], agora);
        }
    }

    public void ContaCom(string? email) => Contas.ObterAsync(default!, default).ReturnsForAnyArgs(
        new ContaEncontrada(Autora.Emissor, "conta-da-pessoa", "Maria de Souza", email));

    /// <summary>A pessoa da conta já consta, com o termo verificado, em outra portaria das mesmas análises.</summary>
    public void ComTermoVerificadoEmOutraPortaria()
    {
        DateTimeOffset agora = DateTimeOffset.UtcNow;
        PessoaDaBanca pessoa = new(Autora.Emissor, "conta-da-pessoa", "Maria de Souza");
        PortariaDeDesignacao outra = Cadastrar("13/2026");
        TermoAssinadoDaBanca termo = TermoAssinadoDaBanca.IniciarPendente(new(Processo, outra.Id, 100, agora.AddHours(1), Autora)).Value!;
        termo.EnviarParaVerificacao(outra.Id, pessoa, "etiqueta", agora);
        termo.RegistrarVerificado(100, new string('a', 64), agora, termo.ChaveDefinitivaPrevista);
        outra.Incluir(new(pessoa, termo.Id, Analise, Autora, agora));
        _outras.Add(outra);
        Termos.ListarAsync(default!, default).ReturnsForAnyArgs([termo]);
        Termos.ObterParaMutacaoAsync(termo.Id, Arg.Any<CancellationToken>()).Returns(termo);
    }

    private readonly List<PortariaDeDesignacao> _outras = [];

    private void Montar()
    {
        Acesso = new(Verificador, Fases(), Configuracao(), Portarias, TimeProvider.System);
        Limite.ReservarAsync(default!, default!, default).ReturnsForAnyArgs(new ConsultaReservada());
        Dominios = Substitute.For<IDominiosInstitucionais>();
        Dominios.Contem("instituicao.test").Returns(true);
        PrepararPortaria();
        DecisaoDaConsulta = new(Acesso, Portarias, Verificador, Registro);
        Busca = new(Limite, Contas, Registro);
        Aproveitavel = new(Portarias, Termos);
        _handler = new(DecisaoDaConsulta, Busca, Aproveitavel, Portarias, Dominios);
        BuscaDaPessoa = new(Busca, Registro, Dominios);
        _inclusao = MontarInclusao(DecisaoDaConsulta, BuscaDaPessoa, (Aproveitavel, Acesso));
        MontarAtualizacaoDeEmail();
        MontarAsOperacoesSobreAPessoa(Acesso);
    }

    private void MontarAtualizacaoDeEmail()
    {
        GravacaoDoContato = new(Portarias, Contatos, Unidade);
        BancasDasPessoas = new(Atuacoes, Cadastros, TimeProvider.System);
        AtualizacaoDeEmail = new(Acesso, DecisaoDaConsulta, BuscaDaPessoa, GravacaoDoContato, Contatos, BancasDasPessoas);
    }

    private void MontarAsOperacoesSobreAPessoa(AcessoAsPortarias acesso)
    {
        Armazenamento.Disponivel.Returns(true);
        TrocaDeTermo = new(acesso, Substitute.For<IProcessoSeletivoRepository>(), Portarias, Termos, Autoria(), Unidade);
        Contatos.ExisteAsync(default, default!, default).ReturnsForAnyArgs(true);
        AlteracaoDeContato = new(acesso, Contatos, new(Portarias, Contatos, Unidade));
        Armazenamento.GerarUrlDeLeituraAsync(default!, default!, default, default).ReturnsForAnyArgs("https://arquivos.test/termo");
        LeituraDoTermo = new(acesso, Termos, Armazenamento, TimeProvider.System);
        EnvioDoTermo = new(acesso, Termos, Armazenamento, Autoria(), Unidade);
        MontarARetiradaEODetalhe(acesso);
    }

    private void MontarARetiradaEODetalhe(AcessoAsPortarias acesso)
    {
        Atuacoes.ListarDesignacoesAtuaisAsync(default, default!, default!, default, default).ReturnsForAnyArgs([]);
        Cadastros.ListarParaLeituraAsync(default, default!, default).ReturnsForAnyArgs(new Dictionary<Guid, CadastroNaRevisao>());
        Contatos.ListarAsync(default, default!, default).ReturnsForAnyArgs([]);
        Termos.ListarAsync(default!, default).ReturnsForAnyArgs([]);
        Portarias.ListarUsosAsync(default!, default).ReturnsForAnyArgs(Array.Empty<UsoDaPortaria>().ToLookup(_ => Guid.Empty));
        Portarias.ObterVersaoAsync(default, default, default).ReturnsForAnyArgs((uint?)7);

        Retirada = new(
            acesso, Substitute.For<IProcessoSeletivoRepository>(), Portarias, BancasDasPessoas,
            new(Atuacoes, Portarias, Termos, Contatos, Autoria()), Unidade);
        Detalhe = new(acesso, Portarias, new(Portarias, Contatos, Termos, BancasDasPessoas));
    }

    private static AutoriaDoAto Autoria()
    {
        IUserContext usuario = Substitute.For<IUserContext>();
        usuario.IsAuthenticated.Returns(true);
        usuario.Issuer.Returns(Autora.Emissor);
        usuario.UserId.Returns(Autora.ContaId);

        return new(usuario, TimeProvider.System);
    }

    private IncluirPessoaNaPortariaCommandHandler MontarInclusao(
        AcessoDaConsultaPorPortaria decisao, BuscaDaPessoaAIncluir busca, (TermoAproveitavel Termo, AcessoAsPortarias Acesso) apoio)
    {
        AutoriaDoAto autoria = Autoria();
        Conferencia = new(Substitute.For<IProcessoSeletivoRepository>(), Portarias, Termos, apoio.Termo, apoio.Acesso, autoria);
        Gravacao = new(Portarias, Contatos, autoria, Unidade);

        return new(decisao, busca, Conferencia, Gravacao);
    }

    private void PrepararPortaria()
    {
        Portaria = Cadastrar("12/2026");
        Portarias.ListarAnalisesAsync(default, default, default).ReturnsForAnyArgs(_ => [.. Portaria.Analises.Select(a => a.AnaliseId)]);
        Portarias.ObterAsync(default, default, default).ReturnsForAnyArgs(Portaria);
        Portarias.ObterComPessoasDasAnalisesAsync(default, default, default!, default).ReturnsForAnyArgs(Portaria);
        Portarias.ListarDaPessoaAsync(default, default!, default).ReturnsForAnyArgs(chamada => DaPessoa(chamada.Arg<PessoaDaBanca>()));
        Portarias.ObterParaAlteracaoAsync(default, default, default).ReturnsForAnyArgs(Portaria);
        Portarias.ListarAsync(default, default).ReturnsForAnyArgs([Portaria]);
        ContaCom("maria@instituicao.test");
        Verificador.PodeAsync(default!, default!, default).ReturnsForAnyArgs(chamada =>
            PodeDesignar && (UnidadePermitida is null || chamada.ArgAt<ResourceContext>(1).UnidadeProprietariaId == UnidadePermitida)
                ? ResultadoDoAcesso.Permitido : ResultadoDoAcesso.Negado);
        Verificador.ExigirAsync(default!, default, default).ReturnsForAnyArgs(_ => PodeDesignar ? ResultadoDoAcesso.Permitido : ResultadoDoAcesso.Negado);
        Verificador.AvaliarAsync(default!, default, default).ReturnsForAnyArgs(chamada => Decidir(chamada.Arg<PermissionRequirement>(), chamada.ArgAt<ResourceContext?>(1)));
    }

    // Como o repositório: só as portarias em que a conta consta.
    private IReadOnlyList<PortariaDeDesignacao> DaPessoa(PessoaDaBanca pessoa) =>
        [.. _outras.Prepend(Portaria).Where(p => p.Pessoas.Any(x => x.Pessoa.EhAMesmaPessoaQue(pessoa)))];

    private PortariaDeDesignacao Cadastrar(string numero)
    {
        DateOnly hoje = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1);

        return PortariaDeDesignacao.Cadastrar(Processo, new(numero, hoje, [Analise]), hoje).Value!;
    }

    private DecisaoDeAcesso Decidir(PermissionRequirement requisito, ResourceContext? recurso) => DecisaoForcada ?? DecisaoDeAcessoDeTeste.Tomada(
        PodeDesignar && recurso?.ResourceId is not null && (UnidadePermitida is null || recurso.UnidadeProprietariaId == UnidadePermitida) && (PodeVerDocumento || requisito != PermissaoSelecao.DocumentosSensiveisConsultar.Requisito) ? ResultadoDoAcesso.Permitido : ResultadoDoAcesso.Negado, requisito, recurso);

    private IUnidadeDasBancasNaVersaoVigente Fases()
    {
        IUnidadeDasBancasNaVersaoVigente fases = Substitute.For<IUnidadeDasBancasNaVersaoVigente>();
        fases.DaFaseAsync(default, default, default).ReturnsForAnyArgs(chamada => SemUnidadeDaFase ? null : new UnidadeDaFase(chamada.ArgAt<Guid>(1), UnidadeDaFase));
        fases.DaEtapaAsync(default, default, default).ReturnsForAnyArgs(_ => SemUnidadeDaEtapa ? null : new UnidadeDaFase(_faseDaEtapa, UnidadeDaEtapa));

        return fases;
    }

    private EnvelopeReidratado CriarCenarioDaConfiguracao()
    {
        ProcessoSeletivo processo = _bancaDaEtapa ? ProcessoComCorrecaoIndependente.ComBancaDaEtapa(3) :
            ProcessoSeletivoConformeBuilder.Criar("PS 2026 — SiSU",
                [BancasDeTeste.DaFase(TipoDeBanca.HomologacaoDasInscricoes, ChaveLocal.Criar("homologacao_2").Value!)], UnidadesDeTeste.Ceps, out _);
        EnvelopeReidratado documento = ApoioDoFormularioApresentado.EnvelopeDoProcesso(processo, []);
        _declarada = documento.Configuracao;
        AnaliseDoProcesso analise = AcessoAsPortarias.DaConfiguracao(documento.Configuracao)
            .First(a => (a.EtapaId is not null) == _bancaDaEtapa);
        Analise = analise.AnaliseId;
        _faseDaEtapa = analise.FaseId;
        return documento;
    }

    private ConfiguracaoVigenteDoProcesso Configuracao()
    {
        EnvelopeReidratado documento = CriarCenarioDaConfiguracao();
        IRegistroCodecsEnvelope codecs = Substitute.For<IRegistroCodecsEnvelope>();
        codecs.Reidratar(default!).ReturnsForAnyArgs(Result<EnvelopeReidratado>.Success(documento));
        codecs.LeAVersao(default!).ReturnsForAnyArgs(true);

        IProcessoSeletivoRepository processos = ApoioDoFormularioApresentado.MockComVersaoVigente(Processo, "{}");
        VersaoConfiguracao versao = processos.ObterVersaoAtualAsync(Processo, CancellationToken.None).GetAwaiter().GetResult()!;
        processos.ObterVersaoVigenteAsync(default, default, default).ReturnsForAnyArgs(versao);

        return new(processos, codecs);
    }
}
