namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ResultadoDaChamada;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ResultadoDaChamada.CenarioDoResultadoDaChamada;

/// <summary>Um processo divulgado com uma chamada, uma banca de mérito e o que a publicação do resultado grava.</summary>
internal sealed class CenarioDaPublicacaoDoResultadoDaChamada
{
    internal const string Modalidade = "LB_PPI";
    internal const string Assinante = "Presidente de teste";
    internal const string ContaId = "conta-de-quem-publica";
    internal static readonly DateOnly DataDoAto = new(2026, 3, 7);

    private readonly Guid _versaoDivulgadaAtoId = Guid.CreateVersion7();
    private readonly List<FaseDaVersaoPublicada> _fasesVigentes = [];
    private readonly Dictionary<Guid, ListaAssinadaDeTeste> _listas = [];

    internal CenarioDaPublicacaoDoResultadoDaChamada(bool comDefinitivo = false)
    {
        Habilitacao = comDefinitivo ? FaseDeHabilitacaoComDefinitivo(Documental) : FaseComBancas(Documental);
        Principal = CenarioDaPublicacaoDoProdutoDoEdital.Documento(Habilitacao.Id);
        Usuario.UserId.Returns(ContaId);
        ResponderPeloQueEstaNoBanco();
        ResponderPelosArquivosDasListas();
        GuardarOQueForGravado();
        PermitirNaUnidade(UnidadesDeTeste.Cga);
    }

    internal CenarioDoResultadoDaChamada Chamadas { get; } = new();
    internal Guid ProcessoId => Chamadas.ProcessoId;
    internal BancaRequerida Documental { get; } = BancasDeTeste.DaFase(TipoDeBanca.AnaliseDocumental);
    internal FaseCronograma Habilitacao { get; }
    internal Guid ProdutoId => Habilitacao.Produtos.Single(p => p.Papel == PapelDaPublicacaoPrevista.Preliminar).Id;
    internal DocumentoAPublicar Principal { get; private set; }

    internal IUnidadeDaFaseNaVersaoVigente Fases { get; } = Substitute.For<IUnidadeDaFaseNaVersaoVigente>();
    internal ICertameDivulgadoRepository Divulgados { get; } = Substitute.For<ICertameDivulgadoRepository>();
    internal IDocumentoAPublicarRepository Documentos { get; } = Substitute.For<IDocumentoAPublicarRepository>();
    internal IPrazoDeRecursoRepository Prazos { get; } = Substitute.For<IPrazoDeRecursoRepository>();
    internal IResultadosDasAvaliacoesRepository Resultados { get; } = Substitute.For<IResultadosDasAvaliacoesRepository>();
    internal IRegistroDeAtoNormativo Registro { get; } = Substitute.For<IRegistroDeAtoNormativo>();
    internal IUserContext Usuario { get; } = Substitute.For<IUserContext>();
    internal IUnitOfWork UnitOfWork { get; } = Substitute.For<IUnitOfWork>();
    internal IPublicacoesDoCalculoRepository PublicacoesDoCalculo { get; } = Substitute.For<IPublicacoesDoCalculoRepository>();
    internal IUnidadeDonaDoProcesso Donos { get; } = Substitute.For<IUnidadeDonaDoProcesso>();
    internal IJulgamentosDeRecurso Julgamentos { get; } = Substitute.For<IJulgamentosDeRecurso>();
    internal IJulgamentosDoDefinitivoRepository JulgamentosDoDefinitivo { get; } = Substitute.For<IJulgamentosDoDefinitivoRepository>();
    internal ICifradorDoParecer Cifrador { get; } = Substitute.For<ICifradorDoParecer>();

    /// <summary>Os arquivos gerados e os assinados das listas prontas.</summary>
    internal List<DocumentoAPublicar> ArquivosDasListas { get; } = [];

    internal List<AtoDoProcesso> AtosGravados { get; } = [];
    internal List<PrazoDeRecurso> PrazosGravados { get; } = [];
    internal List<ResultadoDaAvaliacao> ResultadosGravados { get; } = [];
    internal List<AtoNormativoPublicado> AtosNoRegistroCentral { get; } = [];

    /// <summary>Uma versão com a habilitação e a banca documental, que atende só a modalidade do cenário.</summary>
    internal VersaoConfiguracao PublicarVersao(
        DateOnly? fimDoCalendario = null, DateTimeOffset? fimDoFormulario = null, string? outroFormulario = null)
    {
        VersaoConfiguracao versao = Chamadas.Publicar(new(Habilitacao)
        {
            Formularios =
            [
                FormularioComFim(Habilitacao, fimDoFormulario ?? FimDoEnvio),
                .. outroFormulario is null ? [] : new[] { FormularioComFim(Habilitacao, fimDoFormulario ?? FimDoEnvio, outroFormulario) },
            ],
            FimDoCalendario = fimDoCalendario ?? new(2026, 12, 31),
            Conferencias = new([new ConferenciaDaBancaDeclarada(
                Documental.Chave, [ModalidadeDaConvocacaoCopiada.Criar(Modalidade, Guid.CreateVersion7())], [])]),
        });
        FasesVigentes(Habilitacao);
        return versao;
    }

    /// <summary>Retifica o edital: a mesma fase, com outro identificador do resultado, passa a ser conduzida pela unidade, e só nela se publica.</summary>
    internal FaseCronograma RetificarParaAUnidade(UnidadeResponsavelSnapshot unidade)
    {
        FaseCronograma retificada = FaseDeHabilitacao(Habilitacao.TipoFaseOrigemId, unidade);
        Chamadas.Publicar(new(retificada) { VigenteAPartirDe = InicioDoProcesso.AddDays(1) });
        FasesVigentes(retificada);
        PermitirNaUnidade(unidade);
        // O arquivo do ato é enviado para a fase como a versão vigente a declara.
        Principal = CenarioDaPublicacaoDoProdutoDoEdital.Documento(retificada.Id);
        return retificada;
    }

    /// <summary>As fases da versão vigente, onde o acesso se decide.</summary>
    internal void FasesVigentes(params FaseCronograma[] fases)
    {
        _fasesVigentes.Clear();
        _fasesVigentes.AddRange(fases.Select(static (fase, indice) => new FaseDaVersaoPublicada
        {
            Id = fase.Id,
            TipoFaseOrigemId = fase.TipoFaseOrigemId,
            Codigo = fase.Chave.Valor,
            Chave = fase.Chave.Valor,
            TipoFaseNome = fase.TipoFaseNome,
            UnidadeResponsavelOrigemId = fase.UnidadeResponsavel?.OrigemId,
            Periodo = new JanelaDeTempo(null, null),
            Posicao = new PosicaoDaFaseNoCronograma(indice + 1, NoMesmoMomentoDaAnterior: false),
        }));
    }

    /// <summary>Uma pessoa que enviou os documentos, foi à banca e teve parecer.</summary>
    internal ConvocacaoView ConvocarComParecer(ChamadaPublicadaView chamada)
    {
        ConvocacaoView convocado = ConvocarNaBanca(chamada);
        Chamadas.Concluir(convocado);
        return convocado;
    }

    internal ConvocacaoView ConvocarNaBanca(ChamadaPublicadaView chamada)
    {
        ConvocacaoView convocado = ConvocarSemBanca(chamada);
        Chamadas.Encaminhar(convocado, Documental.Id);
        return convocado;
    }

    internal ConvocacaoView ConvocarSemBanca(ChamadaPublicadaView chamada)
    {
        ConvocacaoView convocado = Chamadas.Convocar(chamada, modalidade: Modalidade);
        Chamadas.Enviar(convocado.InscricaoId, convocado.Id);
        return convocado;
    }

    internal void PermitirNaUnidade(UnidadeResponsavelSnapshot unidade) =>
        Chamadas.Verificador.ExigirAsync(Arg.Any<PermissionRequirement>(), Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>())
            .Returns(pedido => pedido.Arg<ResourceContext?>()!.UnidadeProprietariaId == unidade.OrigemId
                ? ResultadoDoAcesso.Permitido
                : ResultadoDoAcesso.Negado);

    internal void ImpedirPorInscricao() =>
        Chamadas.Verificador.ExigirAsync(Arg.Any<PermissionRequirement>(), Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>())
            .Returns(ResultadoDoAcesso.Impedido);

    internal void TipoVigente(bool vigente) => Chamadas.TipoVigente(vigente);

    /// <summary>O pedido com a lista pronta e assinada da chamada, que passa a existir na primeira vez.</summary>
    internal PublicarResultadoPreliminarDaChamadaCommand Pedido(ChamadaPublicadaView chamada, Guid? produtoId = null)
    {
        ListaAssinadaDeTeste lista = ListaDe(chamada);
        return new(ProcessoId, chamada.ChamadaId, produtoId ?? ProdutoId, "5/2026", DataDoAto, Principal.Id,
            PoliticaDeDivulgacaoConfirmada: true, lista.Documento.Id, [lista.Par]);
    }

    internal ListaAssinadaDeTeste ListaDe(ChamadaPublicadaView chamada)
    {
        if (_listas.TryGetValue(chamada.ChamadaId, out ListaAssinadaDeTeste? existente)) return existente;
        string item = IdentidadeDoItemDoEdital.DaFase(Habilitacao, Habilitacao.Produtos.Single(p => p.Id == ProdutoId)).Chave;
        ListaAssinadaDeTeste lista = ListaAssinadaDeTeste.Criar(OcorrenciaDoItemDoEdital.Criar(ProcessoId, item, 1),
            new ChamadaDeOrigem(chamada.ChamadaId), chamada.VersaoConfiguracaoId, Chamadas.Origem.Resumo, Assinante, Chamadas.Agora);
        Guardar(chamada.ChamadaId, item, lista);
        return lista;
    }

    private void Guardar(Guid chamadaId, string item, ListaAssinadaDeTeste lista)
    {
        ArquivosDasListas.AddRange([lista.Pdf, lista.Planilha, lista.Assinado]);
        Chamadas.Documentos.ObterDaChamadaAsync(ProcessoId, chamadaId, item, lista.Documento.Id, Arg.Any<CancellationToken>())
            .Returns(lista.Documento);
        Chamadas.Documentos.ObterUltimoDaChamadaAsync(ProcessoId, chamadaId, item, Arg.Any<CancellationToken>()).Returns(lista.Documento);
        _listas.Add(chamadaId, lista);
    }

    private AcessoAPublicacaoDaChamada Acesso() => new(Item(), Fases, Chamadas.Verificador);

    private ItemDaChamada Item() => new(Chamadas.Chamadas, Chamadas.Processos, Chamadas.Codecs, new RelogioFixo(Chamadas.Agora));

    /// <summary>O comando inteiro, com o bloqueio e a decisão do acesso.</summary>
    internal Task<(Result<AtoPublicadoDto> Resposta, IEnumerable<object> Eventos)> EnviarAsync(PublicarResultadoPreliminarDaChamadaCommand pedido) =>
        PublicarResultadoPreliminarDaChamadaCommandHandler.Handle(
            pedido, Chamadas.Processos, Acesso(), Preparacao(), Publicacao(), CancellationToken.None);

    /// <summary>O comando inteiro, só com a resposta.</summary>
    internal async Task<Result<AtoPublicadoDto>> PublicarAsync(PublicarResultadoPreliminarDaChamadaCommand pedido) => (await EnviarAsync(pedido)).Resposta;

    /// <summary>As recusas do pedido, na ordem, conferindo que nada foi gravado.</summary>
    internal async Task<IReadOnlyList<FieldError>> RecusasAsync(PublicarResultadoPreliminarDaChamadaCommand pedido)
    {
        int gravados = AtosGravados.Count;
        UnitOfWork.ClearReceivedCalls();

        Result<AtoPublicadoDto> resposta = await PublicarAsync(pedido);

        resposta.IsFailure.Should().BeTrue();
        AtosGravados.Should().HaveCount(gravados);
        await UnitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
        return resposta.Errors;
    }

    private PreparacaoDaPublicacaoDoResultadoDaChamada Preparacao() => new(
        new ConferenciaDoPedidoDoAto(
            new ConferenciaDoProcessoDivulgado(Chamadas.Processos, Divulgados),
            new LeituraDoInstanteDoComando(new RelogioFixo(Chamadas.Agora), Chamadas.Fusos),
            new ConferenciaDosDocumentosDoAto(Documentos, Chamadas.Atos, new DocumentosUtilizaveisNoAto(Chamadas.Verificador, Donos))),
        Chamadas.Localizacao(), Chamadas.Ciclos,
        new ConferenciaDoResultadoAPublicar(Chamadas.ConferenciaDosImpedimentos(), Usuario),
        ListaAssinadaDeTeste.Conferencia(Chamadas.Documentos, Chamadas.Gravados, Chamadas.Origem));

    internal Task<Result<AtoAPublicar>> PrepararDefinitivoAsync(ChamadaPublicadaView chamada)
    {
        return PreparacaoDoDefinitivo().PrepararAsync(PedidoDefinitivo(chamada), Habilitacao.Id, CancellationToken.None);
    }

    internal Task<Result<AtoAPublicar>> PrepararDefinitivoAsync(PublicarResultadoDefinitivoDaChamadaCommand pedido) =>
        PreparacaoDoDefinitivo().PrepararAsync(pedido, Habilitacao.Id, CancellationToken.None);

    internal PublicarResultadoDefinitivoDaChamadaCommand PedidoDefinitivo(ChamadaPublicadaView chamada) =>
        new(ProcessoId, chamada.ChamadaId, Habilitacao.Produtos.Single(p => p.Papel == PapelDaPublicacaoPrevista.Definitivo).Id,
            "5/2026", DataDoAto, Assinante, Principal.Id, true);

    internal Task<(Result<AtoPublicadoDto> Resposta, IEnumerable<object> Eventos)> EnviarDefinitivoAsync(ChamadaPublicadaView chamada) =>
        PublicarResultadoDefinitivoDaChamadaCommandHandler.Handle(
            PedidoDefinitivo(chamada), Chamadas.Processos, Acesso(), PreparacaoDoDefinitivo(), Publicacao(), CancellationToken.None);

    private PreparacaoDaPublicacaoDoDefinitivoDaChamada PreparacaoDoDefinitivo() => new(
        new ConferenciaDoPedidoDoAto(new ConferenciaDoProcessoDivulgado(Chamadas.Processos, Divulgados),
            new LeituraDoInstanteDoComando(new RelogioFixo(Chamadas.Agora), Chamadas.Fusos),
            new ConferenciaDosDocumentosDoAto(Documentos, Chamadas.Atos, new DocumentosUtilizaveisNoAto(Chamadas.Verificador, Donos))),
        Chamadas.Localizacao(), Chamadas.Ciclos, ConferenciaDosPreliminares(),
        new ConferenciaDoTipoDoItem(new ConferenciaDoTipoDeAto(Chamadas.Tipos)), Usuario,
        new JulgamentosDosRecursosDosPreliminares(Prazos, JulgamentosDoDefinitivo));

    internal ConferenciaDosPreliminaresDoDefinitivoDaChamada ConferenciaDosPreliminares() => new(new RecursoContraOsItensPrevistos(
        Prazos, Chamadas.Vigentes,
        new DireitoDaPessoaDeRecorrer([new DecisoesDaPessoaNaClassificacao(Substitute.For<IResultadoDaPessoaNaClassificacao>(), Chamadas.Atos)]), Julgamentos));

    private PublicacaoDoAtoDoProcesso Publicacao() => new(Chamadas.Atos, Prazos, PublicacoesDoCalculo, Resultados,
        JulgamentosDoDefinitivo, Registro, UnitOfWork);

    private void ResponderPeloQueEstaNoBanco()
    {
        Chamadas.Processos.ObterSiglaDaUnidadeAdministradoraAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns("CEPS");
        Chamadas.Processos.ObterAtosCriadoresAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns([_versaoDivulgadaAtoId]);
        AtoDoProcesso abertura = AtoDeAbertura();
        Chamadas.Atos.ObterComAnexosAsync(_versaoDivulgadaAtoId, Arg.Any<CancellationToken>()).Returns(abertura);
        Chamadas.Atos.ListarDocumentosJaUsadosAsync(ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<Guid>());
        Documentos.ListarDoProcessoAsync(ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(pedido => pedido.Arg<IReadOnlyCollection<Guid>>().Contains(Principal.Id) ? [Principal] : []);
        Fases.DoProcessoAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns(_ => _fasesVigentes.ToList());
        CertameDivulgado divulgado = Divulgado();
        Divulgados.ObterParaMutacaoAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns(divulgado);
    }

    private void ResponderPelosArquivosDasListas()
    {
        Chamadas.Gravados.ListarDoProcessoAsync(ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(pedido => [.. ArquivosDasListas.Concat(Chamadas.TextosDosAtos)
                .Where(a => pedido.Arg<IReadOnlyCollection<Guid>>().Contains(a.Id))]);
        Chamadas.Gravados.ListarAssinadosDosArquivosAsync(ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(pedido => [.. ArquivosDasListas.Where(a => a.ArquivoGeradoId is { } id && pedido.Arg<IReadOnlyCollection<Guid>>().Contains(id))]);
    }

    private void GuardarOQueForGravado()
    {
        Chamadas.Atos.AdicionarAsync(Arg.Do<AtoDoProcesso>(AtosGravados.Add), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        Prazos.Adicionar(Arg.Do<PrazoDeRecurso>(PrazosGravados.Add));
        Resultados.AdicionarVarios(Arg.Do<IReadOnlyCollection<ResultadoDaAvaliacao>>(ResultadosGravados.AddRange));
        Registro.RegistrarAsync(Arg.Do<AtoNormativoPublicado>(AtosNoRegistroCentral.Add), Arg.Any<CancellationToken>()).Returns(Result.Success());
    }

    private CertameDivulgado Divulgado() => CertameDivulgado.Criar(
        ProcessoId, new(1, _versaoDivulgadaAtoId, new string('a', 64), "1", "{}", InicioDoProcesso),
        new FacetasDoCertameDivulgado("processo-de-teste", "Processo de teste", "001/2026", [], InicioDoProcesso, FimDoEnvio));

    private static DateTimeOffset InicioDoProcesso => CenarioDoResultadoDaChamada.Publicacao;

    private AtoDoProcesso AtoDeAbertura() => AtoDoProcesso.Registrar(
        new NovoAtoDoProcesso(
            _versaoDivulgadaAtoId, ProcessoId, "EDITAL_ABERTURA", "Edital de abertura", "1/2026", DataDoAto, "Responsável de teste", "ceps", "processo-de-teste",
            Guid.CreateVersion7(), []),
        InicioDoProcesso).Value!;
}
