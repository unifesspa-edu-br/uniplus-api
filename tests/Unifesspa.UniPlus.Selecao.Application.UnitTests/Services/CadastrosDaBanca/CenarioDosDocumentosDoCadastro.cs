namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.CadastrosDaBanca;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Uma inscrição com convocações, envios e documentos que o teste declarar, e a banca que analisa os documentos dela.</summary>
internal sealed class CenarioDosDocumentosDoCadastro
{
    internal const string Habilitacao = "HABILITACAO";

    private static readonly DateTimeOffset Instante = new(2027, 2, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly List<FormularioEnviado> _formularios = [];
    private readonly List<ComprovanteDoEnvio> _comprovantes = [];
    private readonly DocumentosEntreguesDeTeste _documentos;
    private readonly Dictionary<Guid, Guid> _ofertas = [];
    private readonly Dictionary<Guid, string> _rendaPorEnvio = [];
    private readonly BancaDaEtapa _banca;
    private readonly DecisoesDeAcessoDeTeste _acesso = new("avaliadora", PermissaoSelecao.AvaliacoesAvaliar);

    /// <param name="deOutroCenario">A inscrição e a banca que outro cenário já criou, para as duas leituras falarem da mesma pessoa.</param>
    internal CenarioDosDocumentosDoCadastro(PredicadoDnf? publico = null, TipoDeBanca tipo = TipoDeBanca.AnaliseDocumental,
        (Guid ProcessoId, Guid InscricaoId, Guid BancaId)? deOutroCenario = null)
    {
        Processo = new(deOutroCenario?.ProcessoId, deOutroCenario?.InscricaoId) { ComHabilitacao = true };
        _banca = deOutroCenario is { BancaId: var bancaId } ? BancaQueAvaliaCadastrosDeTeste.ComId(bancaId, tipo) : BancaDoTipo(tipo);
        Etapa = BancasDaChamadaDeTeste.Etapa(1, publico, _banca);
        _acesso.DesignadaA(_banca.Id);
        _documentos = new(Processo.InscricaoId);
        Inscricao = Registrar(null, "INSCRICAO");
        Envios.ListarAsync(default!, default).ReturnsForAnyArgs(_ => new EnviosDasInscricoes([.. _formularios], [.. _comprovantes]));
        Envios.ListarDocumentosAsync(default!, default!, default).ReturnsForAnyArgs(chamada =>
            _documentos.Dos(chamada.ArgAt<IReadOnlyCollection<Guid>>(0), chamada.ArgAt<IReadOnlyCollection<Guid>>(1)));
        Convocacoes.OfertasDeCursoAsync(default!, default).ReturnsForAnyArgs(_ => new Dictionary<Guid, Guid>(_ofertas));
        Processo.Respostas.LerDosEnviosAsync(default!, default!, default).ReturnsForAnyArgs(chamada => Respostas(
            chamada.Arg<IReadOnlyCollection<RespostasDeEnvios>>(), chamada.Arg<RespostasPedidas>()));
    }

    internal CenarioDosDadosAnalisados Processo { get; }
    internal EtapaProcesso Etapa { get; }

    /// <summary>O instante dos próximos envios; sem ele, cada envio é uma hora depois do anterior.</summary>
    internal DateTimeOffset? ProximoEnvio { get; set; }

    /// <summary>O envio da inscrição, com o comprovante: só quem se inscreveu é convocado.</summary>
    internal Envio Inscricao { get; }
    internal IVerificadorDeAcesso Verificador => _acesso.Verificador;
    internal IDecisoesDaRequisicao Requisicao { get; } = Substitute.For<IDecisoesDaRequisicao>();
    internal ILeitorDosEnviosDasInscricoes Envios { get; } = Substitute.For<ILeitorDosEnviosDasInscricoes>();
    internal IConvocacaoReader Convocacoes { get; } = Substitute.For<IConvocacaoReader>();

    /// <summary>Um cadastro de uma nova convocação da inscrição, na versão informada, com as exigências que a banca abre.</summary>
    internal async Task<CadastroALer> ConvocarAsync(Guid versaoId, string modalidade = "LB_PPI")
    {
        EncaminhamentoDaConvocacao encaminhamento = EncaminhamentoDaConvocacao.Criar(
            new(Guid.CreateVersion7(), NumeroDaChamada.Criar(1).Value!, Processo.ProcessoId, versaoId),
            new(Guid.CreateVersion7(), Processo.InscricaoId, modalidade), _banca.Id, _banca.Id, Instante);
        _ofertas[encaminhamento.ConvocacaoId] = Guid.CreateVersion7();
        ConfiguracaoVigente versao = (await Processo.Configuracoes.LerDaVersaoAsync(Processo.ProcessoId, versaoId, CancellationToken.None)).Value!;
        return new(Guid.CreateVersion7(), new(versao, _banca, encaminhamento), ExigenciasDaBanca.De(versao.Configuracao, _banca));
    }

    /// <summary>O envio do formulário da habilitação na convocação do cadastro; repetido, é um novo comprovante do mesmo envio.</summary>
    internal Envio EnviarHabilitacao(CadastroALer cadastro, string? renda = null, VinculoVerificado? vinculo = null)
    {
        Envio envio = Registrar(cadastro.Cadastro.Encaminhamento.ConvocacaoId, Habilitacao, vinculo);
        if (renda is not null) _rendaPorEnvio[envio.PreenchimentoId] = renda;
        return envio;
    }

    internal Envio EnviarFormulario(CadastroALer cadastro, string formulario, VinculoVerificado? vinculo = null) =>
        Registrar(cadastro.Cadastro.Encaminhamento.ConvocacaoId, formulario, vinculo);

    /// <summary>Um novo comprovante do envio da inscrição, como o da correção.</summary>
    internal Envio CorrigirInscricao() => Registrar(null, "INSCRICAO");

    internal ArquivoDaApresentacao Trocar(Envio envio, RegraDeComprovacao regra, bool preservaOAnterior) =>
        _documentos.Trocar(envio.PreenchimentoId, regra.DocumentoExigido!, preservaOAnterior);

    internal ArquivoDaApresentacao EntregarCopia(Envio envio, RegraDeComprovacao regra, ArquivoDaApresentacao original) =>
        _documentos.EntregarCopia(envio.PreenchimentoId, regra.DocumentoExigido!, original);

    private static BancaDaEtapa BancaDoTipo(TipoDeBanca tipo) => tipo == TipoDeBanca.PreAnaliseDocumental
        ? BancaQueAvaliaCadastrosDeTeste.QueConfereEPedeReenvio() : BancaQueAvaliaCadastrosDeTeste.Criar(tipo: tipo);

    private Envio Registrar(Guid? convocacaoId, string formulario, VinculoVerificado? vinculo = null)
    {
        FormularioEnviado? enviado = _formularios.Find(f => f.ConvocacaoId == convocacaoId && f.FormularioCodigo == formulario);
        DateTimeOffset instante = ProximoEnvio ?? Instante.AddHours(_comprovantes.Count);
        if (enviado is null) _formularios.Add(enviado = new(Guid.CreateVersion7(), Processo.InscricaoId, convocacaoId, formulario, instante));
        ComprovanteDoEnvio comprovante = new(Guid.CreateVersion7(), Processo.InscricaoId, convocacaoId, convocacaoId is null ? null : formulario, instante, vinculo);
        _comprovantes.Add(comprovante);
        return new(enviado.PreenchimentoId, comprovante.Id, comprovante.Instante);
    }

    /// <summary>Apresenta o documento no envio, com um arquivo por situação informada; a recusa e a verificação em curso não o entregam.</summary>
    internal ArquivoDaApresentacao[] Entregar(Envio envio, RegraDeComprovacao regra, params SituacaoDoArquivoDoCandidato[] situacoes) =>
        Entregar(envio, regra, membro: null, situacoes);

    internal ArquivoDaApresentacao[] Entregar(Envio envio, RegraDeComprovacao regra, string? membro, params SituacaoDoArquivoDoCandidato[] situacoes) =>
        _documentos.Entregar(envio.PreenchimentoId, regra.DocumentoExigido!, membro, situacoes);

    /// <summary>Diz o que o comprovante do envio lista.</summary>
    internal void Listar(Envio envio, params ArquivoDaApresentacao[] arquivos) => _documentos.Listar(envio.ComprovanteId, arquivos);

    private Dictionary<Guid, RespostasLidas> Respostas(IReadOnlyCollection<RespostasDeEnvios> envios, RespostasPedidas pedidas) =>
        envios.ToDictionary(static envio => envio.Chave, envio => Processo.Lida(pedidas, _rendaPorEnvio
            .Where(resposta => envio.PreenchimentoIds.Contains(resposta.Key))
            .ToDictionary(static _ => CenarioDosDadosAnalisados.RendaDeclarada, static resposta => resposta.Value, StringComparer.Ordinal)));

    internal Task<Result<IReadOnlyDictionary<Guid, DocumentosEDadosDoCadastro>>> TentarObterAsync(params CadastroALer[] cadastros) =>
        Documentacao().ObterAsync(cadastros, Decisao(), CancellationToken.None);

    /// <summary>O repositório dos arquivos entregues.</summary>
    internal IDocumentoDaInscricaoRepository Arquivos => _documentos.Repositorio;

    internal ItensDoCadastroAberto ItensAbertos() => new(Documentacao());

    /// <summary>Os itens como a resposta do cadastro aberto os leva.</summary>
    internal async Task<ItensDoCadastro> ListarItensAsync(CadastroALer cadastro) => (await ItensAbertos()
        .ListarAsync(cadastro.AvaliacaoId, cadastro.Cadastro, Decisao(), CancellationToken.None)).Value!;

    /// <summary>O que a pessoa declarou, como a resposta do cadastro aberto o leva.</summary>
    internal async Task<IReadOnlyList<SecaoDeclaradaDto>> ListarDeclaradosAsync(CadastroALer cadastro) =>
        SecoesDeclaradasDoCadastro.Montar(cadastro.Cadastro.Versao, (await ListarItensAsync(cadastro)).Lido.DadosLidos);

    /// <summary>Os dados calculados de cada pessoa, como a resposta do cadastro aberto os leva.</summary>
    internal async Task<IReadOnlyList<DadosCalculadosDaPessoaDto>> ListarCalculadosAsync(CadastroALer cadastro) =>
        DadosCalculadosDoCadastro.Montar(cadastro.Cadastro.Versao, (await ListarItensAsync(cadastro)).Lido.DadosLidos);

    /// <summary>Os dados que um item de conferência cita, com as respostas dos envios do cadastro.</summary>
    internal async Task<Result<IReadOnlyDictionary<string, DadoResolvido>>> ResolverDadosAsync(CadastroALer cadastro, params string[] citados)
    {
        CadastroLido lido = (await new LeituraDosCadastros(Processo.Inscricoes, Convocacoes, Envios).LerSemDocumentosAsync([cadastro], CancellationToken.None))[0];
        return await Apuracao().ResolverDadosAsync(cadastro.Cadastro.Versao, citados, lido, CancellationToken.None);
    }

    private DocumentosDoCadastro Documentacao() => new(new(Verificador, Requisicao), new(Processo.Inscricoes, Convocacoes, Envios), Apuracao());

    private ApuracaoDosCadastros Apuracao() => new(Processo.Respostas, Processo.Datas, Processo.Fuso);

    internal async Task<DocumentosEDadosDoCadastro> ObterAsync(CadastroALer cadastro) => (await TentarObterAsync(cadastro)).Value![cadastro.AvaliacaoId];

    private DecisaoPermitida Decisao()
    {
        PermissionRequirement avaliar = PermissaoSelecao.AvaliacoesAvaliar.Requisito;
        ResourceContext recurso = AcessoAoProcesso.AvaliacaoDaInscricao(new UnidadeDaFase(Guid.CreateVersion7(), UnidadesDeTeste.Ceps.OrigemId),
            Processo.ProcessoId, Etapa.Id, _banca.Id, Processo.InscricaoId).Value!;
        return (DecisaoPermitida)_acesso.Decidir(avaliar, recurso.ComSensibilidade(avaliar.Sensibilidade));
    }

    /// <summary>Um envio gravado, com o comprovante dele.</summary>
    internal sealed record Envio(Guid PreenchimentoId, Guid ComprovanteId, DateTimeOffset Instante);
}
