namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PreAnalise;

using System.Text.Json;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>O cadastro numa banca de pré-análise, com o que a conclusão e a reabertura usam. Dados fictícios.</summary>
public abstract class CenarioDaPreAnaliseDoCadastro
{
    private protected const string Formulario = "HABILITACAO";
    private protected const string NomeDaMae = "NOME_DA_MAE";

    private protected static readonly Guid Motivo = Guid.CreateVersion7();

    private protected readonly BancaDaEtapa _banca = BancaDePreAnaliseDeTeste.Criar();
    private protected readonly CenarioDoParecerDeTeste _cenario;
    private protected readonly IConvocacaoReader _convocacoes = Substitute.For<IConvocacaoReader>();
    private protected readonly IProcessoSeletivoRepository _processos = Substitute.For<IProcessoSeletivoRepository>();
    private protected readonly IRegistroCodecsEnvelope _codecs = Substitute.For<IRegistroCodecsEnvelope>();
    private protected readonly Guid _comprovanteDoFormulario = Guid.CreateVersion7();
    private protected readonly IComprovanteDaInscricaoRepository _enviosDepoisDaLeitura = Substitute.For<IComprovanteDaInscricaoRepository>();
    private protected ConclusaoDaPreAnalise? _gravada;
    private protected DocumentoDoCadastro[] _documentos = [];

    protected CenarioDaPreAnaliseDoCadastro()
    {
        _cenario = new(_banca);
        _cenario.Avaliacoes.When(avaliacoes => avaliacoes.AdicionarConclusao(Arg.Any<ConclusaoDaPreAnalise>()))
            .Do(chamada => _gravada = chamada.Arg<ConclusaoDaPreAnalise>());
        Cifrar();
    }

    private protected static DocumentoExigido DocumentoDoFormulario() => DocumentoExigidoDeTeste.Novo()
        .NaFase(Guid.CreateVersion7())
        .NoFormulario(CodigoDoFormulario.Criar(Formulario).Value!)
        .Criar().Value!;

    private protected static DocumentoDoCadastro Entregue(DocumentoExigido exigencia) => new(exigencia, GrupoCodigo: null, OcorrenciaId: null,
        Dispensada: false, AcessoPermitido: true,
        [.. "ab".Select(static letra => new ArquivoDoCadastro(Guid.CreateVersion7(), "Arquivo", FormatoPermitido.Pdf, 2048, new(letra, 64)))],
        new ComprovanteDoEnvio(Guid.CreateVersion7(), Guid.CreateVersion7(), null, Formulario, DateTimeOffset.UnixEpoch, null));

    private protected static PedidoInformado Pedido() => new(new(null, NomeDaMae, null), Motivo, "Nome incompleto.");

    private protected void DuranteACifra(Action acao) =>
        _cenario.Cifrador.CifrarAsync(Arg.Any<ConteudoDasMarcacoes>(), Arg.Any<CancellationToken>()).Returns(_ =>
        {
            acao();
            return ConteudoCifradoDasMarcacoes.Reidratar([3]);
        });

    private protected void Alterar(string alterado)
    {
        switch (alterado)
        {
            case "envio":
                _enviosDepoisDaLeitura.ObterEmissoesAsync(default!, default)
                    .ReturnsForAnyArgs([new EmissaoDoComprovante(_cenario.Encaminhamento.InscricaoId, CenarioDoParecerDeTeste.Instante)]);
                break;
            case "avaliação":
                _cenario.Avaliacoes.ObterVersaoDaLinha(_cenario.Avaliacao).Returns(CenarioDoParecerDeTeste.VersaoDaLinha + 1);
                break;
            default:
                SalvarRascunhoPorOutraAba();
                break;
        }
    }

    private protected void SalvarRascunhoPorOutraAba() =>
        _cenario.Rascunhos.LerAsync(_cenario.Avaliacao.AtribuicaoVigenteId!.Value, Arg.Any<CancellationToken>()).Returns(
            new RascunhoLido(RascunhoDaConferencia.Criar(Guid.CreateVersion7(), _cenario.Avaliacao,
                ConteudoCifradoDaConferencia.Reidratar([9]), CenarioDoParecerDeTeste.Instante), "3"));

    private protected Task<Result<PreAnaliseConcluidaDto>> ConcluirAsync(params PedidoInformado[] pedidos) => ConcluirAsync(null, pedidos);

    private protected Task<Result<PreAnaliseConcluidaDto>> ConcluirAsync(string? versaoDasMarcacoes, params PedidoInformado[] pedidos) =>
        ConcluirAsync(Servico(), versaoDasMarcacoes, pedidos);

    private protected Task<Result<PreAnaliseConcluidaDto>> ConcluirNoRelogioAsync(TimeProvider relogio, params PedidoInformado[] pedidos) =>
        ConcluirAsync(Servico(relogio), null, pedidos);

    private protected Task<Result<PreAnaliseConcluidaDto>> ConcluirAsync(
        ConclusaoDaPreAnaliseDoCadastro servico, string? versaoDasMarcacoes, PedidoInformado[] pedidos) =>
        servico.ConcluirAsync(new ConcluirPreAnaliseCommand(_cenario.Encaminhamento.ProcessoSeletivoId, _cenario.Ato,
            _cenario.Avaliacao.Id, PrecondicaoIfMatch.DeTags([_cenario.ETag]), versaoDasMarcacoes, new([], pedidos, null)),
            Lido(), CancellationToken.None);

    private protected void Cifrar()
    {
        _cenario.Cifrador.CifrarAsync(Arg.Any<ConteudoDasMarcacoes>(), Arg.Any<CancellationToken>())
            .Returns(ConteudoCifradoDasMarcacoes.Reidratar([3]));
        _cenario.Cifrador.CifrarAsync(Arg.Any<ConteudoDoItemDoPedido>(), Arg.Any<CancellationToken>())
            .Returns(ConteudoCifradoDoParecer.Reidratar([4]));
        _cenario.Cifrador.ResumirAsync(default, default, default).ReturnsForAnyArgs([5]);
        _cenario.Cifrador.CifrarAsync(Arg.Any<IReadOnlyList<DocumentoLidoNaPreAnalise>>(), Arg.Any<CancellationToken>()).Returns([]);
        _cenario.Cifrador.CifrarAsync(Arg.Any<ConteudoDoRascunho>(), Arg.Any<CancellationToken>())
            .Returns(ConteudoCifradoDaConferencia.Reidratar([9]));
    }

    // A convocação da pessoa pede um só formulário, com o prazo que o teste escolhe.
    private protected void PublicarFormulario(DateTimeOffset fimDoPrazo)
    {
        Guid processoId = _cenario.Encaminhamento.ProcessoSeletivoId;
        VersaoConfiguracao versao = DivulgacaoDeTeste.VersaoSemReferenciaTemporal(processoId);
        DivulgacaoDeTeste.ConfigurarVersao(_processos, _codecs, versao, BancaDePreAnaliseDeTeste.Configuracao(
            _banca, BancaDePreAnaliseDeTeste.DaFase, new FormularioPedidoDeTeste(Formulario, fimDoPrazo)));
        _convocacoes.DaInscricaoAsync(_cenario.Encaminhamento.InscricaoId, Arg.Any<CancellationToken>()).Returns(
            [new ConvocacaoView(_cenario.Encaminhamento.ConvocacaoId, _cenario.Encaminhamento.ChamadaId, _cenario.Encaminhamento.InscricaoId, 1,
                processoId, BancaDePreAnaliseDeTeste.FaseDaChamada, versao.Id,
                new PeriodoDeEnvioView(CenarioDoParecerDeTeste.Instante.AddDays(-5), CenarioDoParecerDeTeste.Instante.AddDays(5)),
                new GrupoDeVagasDeOrigemView(Guid.CreateVersion7(), "AC", "Ampla concorrência"))]);
    }

    // O cadastro lido antes dos bloqueios, da banca de pré-análise, com um dado declarado e sem lista de conferência.
    private protected CadastroLidoAntesDasTravas Lido()
    {
        ConteudoDoCadastro doParecer = _cenario.Lido().Conteudo;
        ConteudoDoCadastro conteudo = doParecer with
        {
            DadosDeclarados = [new SecaoDeclaradaDto(Formulario, "dados", null, [Dado()], [])],
            PreAnalise = new(_banca, [new MotivoParaDecidirDto(Motivo, doParecer.Motivos[0].Tipo, "M1", "Ilegível.", doParecer.Motivos[0].Sentido)]),
            Documentos = ComOEnvioDoFormulario(doParecer.Documentos),
        };
        DocumentosDoParecer documentos = new(_cenario.Itens, [], [], _cenario.ComprovantesLidos,
            new(null!, _cenario.Avaliacao, null!, conteudo));
        return new(_cenario.Avaliacao, _cenario.Encaminhamento, documentos, new EnviosVistos(_cenario.Encaminhamento.InscricaoId, 0));
    }

    private protected ItensDoCadastro ComOEnvioDoFormulario(ItensDoCadastro itens) => itens with
    {
        Lido = itens.Lido with { Documentos = _documentos, ComprovantesDosFormularios = new Dictionary<string, Guid> { [Formulario] = _comprovanteDoFormulario } },
    };

    private protected static DadoAnalisadoDto Dado() => new(NomeDaMae, "Nome da mãe", string.Empty,
        CodigoComRotulo<FormaDoValorDoItem>.De(Enum.GetValues<FormaDoValorDoItem>()[^1]),
        CodigoComRotulo<ExibicaoDoValorDoItem>.De(Enum.GetValues<ExibicaoDoValorDoItem>()[^1]), SemAcesso: false, Valor: null);

    private protected FormulariosDaBancaNaConvocacao Formularios() => new(_convocacoes, _processos, _codecs);

    private protected void DuranteAEspera(Action acao) => _cenario.Processos
        .When(static processos => processos.TravarParaLeituraAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())).Do(_ => acao());

    private protected Task<Result<PreAnaliseReabertaDto>> ReabrirAsync(params ComprovanteInscricao[] emitidos) =>
        ReabrirAsync((IReadOnlyList<ComprovanteInscricao>)emitidos);

    private protected Task<Result<PreAnaliseReabertaDto>> ReabrirAsync(IReadOnlyList<ComprovanteInscricao> emitidos)
    {
        _cenario.Avaliacoes.ObterUltimaConclusaoAsync(_cenario.Avaliacao.Id, Arg.Any<CancellationToken>()).Returns(_gravada);
        _cenario.Cifrador.DecifrarMarcacoesAsync(default, default!, default)
            .ReturnsForAnyArgs(chamada => new ConteudoDasMarcacoes(chamada.Arg<Guid>(), EscolhaDaListaId: null, []));
        IComprovanteDaInscricaoRepository comprovantes = Substitute.For<IComprovanteDaInscricaoRepository>();
        comprovantes.ListarDaInscricaoAsync(default, default).ReturnsForAnyArgs(_ => [.. emitidos]);
        return Reabertura(comprovantes).ReabrirAsync(new ReabrirPreAnaliseCommand(_cenario.Encaminhamento.ProcessoSeletivoId,
            _cenario.Ato, _cenario.Avaliacao.Id, PrecondicaoIfMatch.DeTags([_cenario.ETag])), Lido(), CancellationToken.None);
    }

    private protected ComprovanteInscricao EnvioDepoisDaConclusao() => ComprovanteInscricao.EmitirDaConvocacao(
        _cenario.Encaminhamento.InscricaoId, "000123", CenarioDoParecerDeTeste.Instante.AddMinutes(1),
        PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null), new Dictionary<string, JsonElement>(),
            new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), []),
        new Dictionary<string, JsonElement>(), [],
        new(_cenario.Encaminhamento.ConvocacaoId, Formulario, Guid.CreateVersion7(), new("AC", "Ampla concorrência"), null));

    private protected ReaberturaDaPreAnaliseDoCadastro Reabertura(IComprovanteDaInscricaoRepository comprovantes) => new(
        new PreparoDaReaberturaDaPreAnalise(_cenario.Avaliacoes, new(_cenario.Cifrador), Formularios(), comprovantes, _cenario.Cadastros),
        _cenario.ConferenciaDeMarcacao(),
        new GravacaoDaReaberturaDaPreAnalise(_cenario.Avaliacoes, _cenario.Rascunhos, _cenario.Unidade),
        new EnviosDaInscricao(_enviosDepoisDaLeitura),
        new TravasDoCadastro(_cenario.Processos, Substitute.For<IComposicaoDaBancaRepository>(), _cenario.Designacoes,
            _cenario.Avaliacoes),
        Autoria(), _cenario.Avaliacoes);

    private protected static AutoriaDoAto Autoria(TimeProvider? relogio = null)
    {
        IUserContext usuario = Substitute.For<IUserContext>();
        usuario.Issuer.Returns(CenarioDoParecerDeTeste.Pessoa.Emissor);
        usuario.UserId.Returns(CenarioDoParecerDeTeste.Pessoa.ContaId);
        return new(usuario, relogio ?? DivulgacaoDeTeste.Relogio);
    }

    private protected static IPreenchimentoDaConvocacaoRepository Preenchimentos()
    {
        IPreenchimentoDaConvocacaoRepository preenchimentos = Substitute.For<IPreenchimentoDaConvocacaoRepository>();
        preenchimentos.ObterConteudoAsync(default, default!, default, default).ReturnsForAnyArgs(
            PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null),
                new Dictionary<string, JsonElement> { [NomeDaMae] = JsonSerializer.SerializeToElement("Ana") },
                new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), []));
        return preenchimentos;
    }

    private protected ConclusaoDaPreAnaliseDoCadastro Servico(TimeProvider? relogio = null)
    {
        PreparoDaConclusaoDaPreAnalise preparo = new(
            new ContextoDosPedidosDoCadastro(Formularios(), new PedidosEntreguesDaConvocacao(_cenario.Avaliacoes,
                Substitute.For<IComprovanteDaInscricaoRepository>(), new(Preenchimentos(), _cenario.Cifrador))),
            _cenario.Cifrador, Preenchimentos(), Formularios());
        return new(_cenario.ConferenciaDeMarcacao(), preparo,
            new GravacaoDaConclusaoDaPreAnalise(_cenario.Avaliacoes, _cenario.Rascunhos, _cenario.Unidade),
            new EnviosDaInscricao(_enviosDepoisDaLeitura),
            new TravasDoCadastro(_cenario.Processos, Substitute.For<IComposicaoDaBancaRepository>(), _cenario.Designacoes,
                _cenario.Avaliacoes),
            Autoria(relogio), _cenario.Avaliacoes);
    }
}
