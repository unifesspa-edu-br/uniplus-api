namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Queries;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Queries.ModelosFormulario;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport.DeclaracoesDeModeloDeTeste;

/// <summary>
/// A pré-visualização avalia o modelo contra respostas simuladas pelo avaliador da inscrição
/// (UNI-REQ-0145): exibição e obrigatoriedade de itens e termos, restrições violadas, pressupostos
/// da inscrição e derivados por regra do catálogo.
/// </summary>
public sealed class PreVisualizarModeloFormularioQueryHandlerTests
{
    private const string Finalidade = "Verificação dos requisitos do processo seletivo.";
    private const HipoteseLegalTratamento Hipotese = HipoteseLegalTratamento.CumprimentoObrigacaoLegal;

    private static readonly PaginaDoModelo Dados = new("DADOS", 0, TipoPaginaFormulario.Secao, null, "Dados", null, null, null);
    private static readonly PaginaDoModelo Revisao = new("REVISAO", 1, TipoPaginaFormulario.Bloco, BlocoSistema.RevisaoEAceite, "Revisão", null, null, null);

    private readonly IModeloFormularioRepository _repository = Substitute.For<IModeloFormularioRepository>();
    private readonly IDadoCandidatoRepository _dados = Substitute.For<IDadoCandidatoRepository>();
    private readonly ICondicaoAtendimentoRepository _condicoes = Substitute.For<ICondicaoAtendimentoRepository>();
    private readonly IRecursoAcessibilidadeRepository _recursos = Substitute.For<IRecursoAcessibilidadeRepository>();
    private readonly ITipoDeficienciaRepository _tiposDeficiencia = Substitute.For<ITipoDeficienciaRepository>();
    private readonly IBaseLegalDoFadaRepository _basesDoFada = Substitute.For<IBaseLegalDoFadaRepository>();
    private readonly DadoCandidato _certificado = Declarado("CERTIFICADO");
    private readonly OpcoesDoCadastroInstitucional _cadastro;

    public PreVisualizarModeloFormularioQueryHandlerTests()
    {
        _cadastro = new OpcoesDoCadastroInstitucional(_condicoes, _recursos, _tiposDeficiencia, _basesDoFada);
        _dados.ListarTodosAsync(Arg.Any<CancellationToken>()).Returns(_ => [_certificado]);
    }

    [Fact(DisplayName = "O pressuposto simulado decide a exibição; sem ele, a exibição fica indeterminada")]
    public async Task Handle_PressupostoSimulado_DecideAExibicao()
    {
        ModeloFormulario modelo = Modelo([Item("CERTIFICADO", 0, exibicao: Quando("CONCLUSAO_REGULAR", true))], pressupostos: ["CONCLUSAO_REGULAR"]);

        PreVisualizacaoDoModeloDto com = await PreVisualizarAsync(modelo, pressupostos: new() { ["CONCLUSAO_REGULAR"] = true });
        PreVisualizacaoDoModeloDto sem = await PreVisualizarAsync(modelo);

        com.Itens.Single().Should().BeEquivalentTo(new { DadoCodigo = "CERTIFICADO", PaginaCodigo = "DADOS", Visivel = "VERDADEIRO", Obrigatorio = "VERDADEIRO" });
        sem.Itens.Single().Visivel.Should().Be("INDETERMINADO");
    }

    [Fact(DisplayName = "O pressuposto em branco é não informado: nem a condição DIFERENTE se cumpre")]
    public async Task Handle_PressupostoEmBranco_TrataComoNaoInformado()
    {
        PredicadoDnf diferente = PredicadoDnf.CriarDeCondicoesAgrupadas(
            [(0, CondicaoDnf.Criar("FORMA_CONCLUSAO", Operador.Diferente, JsonSerializer.SerializeToElement("REGULAR")).Value!)]).Value!;
        ModeloFormulario modelo = Modelo([Item("CERTIFICADO", 0, exibicao: diferente)], pressupostos: ["FORMA_CONCLUSAO"]);

        PreVisualizacaoDoModeloDto resultado = await PreVisualizarAsync(modelo, pressupostos: new() { ["FORMA_CONCLUSAO"] = "  " });

        resultado.Itens.Single().Visivel.Should().Be("FALSO");
    }

    [Fact(DisplayName = "A resposta que viola restrição aparece com o tipo da restrição")]
    public async Task Handle_RespostaForaDaRestricao_DevolveOTipoDaRestricao()
    {
        ItemDoModelo idade = Item("IDADE", 0, TipoDeCampo.Numero).ComRestricoes([RestricoesDeValor.Faixa(0, 10).Value!]);

        PreVisualizacaoDoModeloDto resultado = await PreVisualizarAsync(Modelo([idade]), respostas: new() { ["IDADE"] = 20 });

        resultado.Itens.Single().RestricoesVioladas.Should().Equal("FAIXA_NUMERICA");
    }

    [Fact(DisplayName = "O derivado por regra do catálogo é resolvido com as respostas e decide a exibição")]
    public async Task Handle_DerivadoDoCatalogo_DecideAExibicao()
    {
        DadoCandidato perfil = CriacaoDoDado.CriarDerivadoDoAdministrador(
            new DescritivoDoDado("PERFIL", "Perfil", "Descrição do dado."),
            new DefinicaoDoDado(TipoDoDado.SimOuNao, null, null, null, "INSCRICAO", EscopoDado.Candidato, ClassificacaoDeProtecao.Pessoal, Finalidade, Hipotese)).Value!;
        perfil.DefinirRegrasPadrao([RegraDerivacao.CriarBooleana(Quando("CERTIFICADO", true))], new CatalogoDeDados([_certificado, perfil], []))
            .IsSuccess.Should().BeTrue();
        _dados.ListarTodosAsync(Arg.Any<CancellationToken>()).Returns([_certificado, perfil]);
        ModeloFormulario modelo = Modelo(
            [Item("CERTIFICADO", 0), Item("DECLARACAO", 1, exibicao: Quando("PERFIL", true))],
            derivacoes: new(StringComparer.Ordinal) { ["PERFIL"] = ["CERTIFICADO"] });

        PreVisualizacaoDoModeloDto resultado = await PreVisualizarAsync(modelo, respostas: new() { ["CERTIFICADO"] = true });

        resultado.Itens.Single(static i => i.DadoCodigo == "DECLARACAO").Visivel.Should().Be("VERDADEIRO");
    }

    [Fact(DisplayName = "O termo aparece conforme as respostas")]
    public async Task Handle_TermoCondicionado_SegueAsRespostas()
    {
        TermoDoModelo termo = new(
            "BANCO_CENTRAL", 0, Guid.NewGuid(), Guid.NewGuid(), new ExibicaoEObrigatoriedade(Quando("CERTIFICADO", true), Obrigatoriedade.Sempre));
        ModeloFormulario modelo = Modelo([Item("CERTIFICADO", 0)], termos: [termo]);

        PreVisualizacaoDoModeloDto resultado = await PreVisualizarAsync(modelo, respostas: new() { ["CERTIFICADO"] = false });

        resultado.Termos.Single().Should().BeEquivalentTo(new { Codigo = "BANCO_CENTRAL", Visivel = "FALSO" });
    }

    [Fact(DisplayName = "Modelo inexistente é recusado como não encontrado")]
    public async Task Handle_ModeloInexistente_RecusaNaoEncontrado()
    {
        Kernel.Results.Result<PreVisualizacaoDoModeloDto> resultado = await PreVisualizarModeloFormularioQueryHandler.Handle(
            new PreVisualizarModeloFormularioQuery(Guid.NewGuid(), new(null, null, null)), _repository, _dados, _cadastro, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("ModeloFormulario.NaoEncontrado");
    }

    [Fact(DisplayName = "A pré-visualização avalia o grupo repetível: a exibição de cada campo em cada ocorrência e a contagem")]
    public async Task Handle_GrupoRepetivel_AvaliaCadaOcorrencia()
    {
        ModeloFormulario modelo = Modelo([Item("CERTIFICADO", 0)], grupos: [ComposicaoFamiliar(minimo: 1, maximo: 2)]);

        PreVisualizacaoDoModeloDto resultado = await PreVisualizarAsync(modelo, grupos: new() { ["COMPOSICAO_FAMILIAR"] = TrabalhaNoCampoEDeixaDeTrabalhar() });

        GrupoPreVisualizadoDto grupo = resultado.Grupos.Should().ContainSingle().Which;
        grupo.ContagemValida.Should().BeTrue();
        grupo.Ocorrencias.Select(static o => (o.Id, o.Itens.Single(static i => i.DadoCodigo == "DECLARACAO_RURAL").Visivel))
            .Should().Equal(("m1", "VERDADEIRO"), ("m2", "FALSO"));
    }

    [Fact(DisplayName = "A resposta fora das opções que o catálogo oferta não vale, como no formulário apresentado que o front interpreta")]
    public async Task Handle_RespostaForaDaOferta_NaoVale()
    {
        _dados.ListarTodosAsync(Arg.Any<CancellationToken>()).Returns(_ => [_certificado, CorComAmarelaDesativada()]);
        ModeloFormulario modelo = Modelo([
            Item("COR_RACA", 0, TipoDeCampo.EscolhaUnica),
            Item("CERTIFICADO", 1, exibicao: Quando("COR_RACA", "AMARELA")),
        ]);

        PreVisualizacaoDoModeloDto resultado = await PreVisualizarAsync(modelo, respostas: new() { ["COR_RACA"] = "AMARELA" });

        resultado.Itens.Single(static i => i.DadoCodigo == "CERTIFICADO").Visivel.Should().NotBe(
            "VERDADEIRO", "o valor desativado no catálogo não é ofertado, e a resposta com ele é descartada");
    }

    [Fact(DisplayName = "A resposta fora do cadastro institucional que o modelo oferta não vale")]
    public async Task Handle_RespostaForaDoCadastroInstitucional_NaoVale()
    {
        _condicoes.ListarVivosParaLeituraAsync(Arg.Any<CancellationToken>()).Returns([CondicaoAtendimentoEspecializado.Criar("TEA", "Autismo", null).Value!]);
        _dados.ListarTodosAsync(Arg.Any<CancellationToken>()).Returns(_ => [_certificado, Declarado("CONDICAO_ATENDIMENTO", TipoDoDado.Opcao, FonteValoresDado.OpcoesDoProcesso)]);
        ModeloFormulario modelo = Modelo([
            Item("CONDICAO_ATENDIMENTO", 0, TipoDeCampo.EscolhaUnica),
            Item("CERTIFICADO", 1, exibicao: Quando("CONDICAO_ATENDIMENTO", "TEA")),
        ]);

        PreVisualizacaoDoModeloDto dentro = await PreVisualizarAsync(modelo, respostas: new() { ["CONDICAO_ATENDIMENTO"] = "TEA" });
        PreVisualizacaoDoModeloDto fora = await PreVisualizarAsync(modelo, respostas: new() { ["CONDICAO_ATENDIMENTO"] = "OUTRA" });

        dentro.Itens.Single(static i => i.DadoCodigo == "CERTIFICADO").Visivel.Should().Be("VERDADEIRO");
        fora.Itens.Single(static i => i.DadoCodigo == "CERTIFICADO").Visivel.Should().NotBe("VERDADEIRO");
    }

    [Fact(DisplayName = "A pré-visualização diz de cada seção se ela aparece e as opções vigentes do campo de escolha")]
    public async Task Handle_SecoesEOpcoes()
    {
        OpcoesPermitidas filtro = new([new OpcoesCondicionadas(Quando("CERTIFICADO", true), ["COM_CERTIFICADO"])]);
        ModeloFormulario modelo = Modelo([
            Item("CERTIFICADO", 0),
            Item("SITUACAO", 1, TipoDeCampo.EscolhaUnica).ComObrigatoriedade(Obrigatoriedade.Nunca).ComRestricoes([filtro]),
        ]);

        PreVisualizacaoDoModeloDto resultado = await PreVisualizarAsync(modelo, respostas: new() { ["CERTIFICADO"] = true });

        resultado.Secoes.Should().ContainSingle().Which.Should().Be(new SecaoPreVisualizadaDto("DADOS", "VERDADEIRO"));
        resultado.Itens.Single(static i => i.DadoCodigo == "SITUACAO").Opcoes.Should().BeEquivalentTo(
            new OpcoesPreVisualizadasDto(["COM_CERTIFICADO"], true));
    }

    [Fact(DisplayName = "Ocorrência simulada sem identidade própria no grupo é recusada com o caminho dela")]
    public async Task Handle_OcorrenciaSemIdentidade_Recusa()
    {
        GrupoDoModelo familia = new(
            "COMPOSICAO_FAMILIAR", 1, "DADOS", "Composição familiar", new OcorrenciasDoGrupo(0, null, IncluiCandidato: false),
            new ExibicaoEObrigatoriedade(null, Obrigatoriedade.Nunca), [Subitem("TRABALHA_NO_CAMPO", 0)]);
        ModeloFormulario modelo = Modelo([Item("CERTIFICADO", 0)], grupos: [familia]);

        Kernel.Results.Result<PreVisualizacaoDoModeloDto> resultado = await ResultadoDaPreVisualizacaoAsync(
            modelo, grupos: new() { ["COMPOSICAO_FAMILIAR"] = [new OcorrenciaRecebida("m1", null), new OcorrenciaRecebida("m1", null)] });

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("ModeloFormulario.OcorrenciaSimuladaInvalida");
        await _dados.DidNotReceiveWithAnyArgs().ListarTodosAsync(default);
    }

    private async Task<PreVisualizacaoDoModeloDto> PreVisualizarAsync(
        ModeloFormulario modelo,
        Dictionary<string, object>? respostas = null,
        Dictionary<string, object>? pressupostos = null,
        Dictionary<string, IReadOnlyList<OcorrenciaRecebida>?>? grupos = null)
    {
        Kernel.Results.Result<PreVisualizacaoDoModeloDto> resultado = await ResultadoDaPreVisualizacaoAsync(modelo, respostas, pressupostos, grupos);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        return resultado.Value!;
    }

    private Task<Kernel.Results.Result<PreVisualizacaoDoModeloDto>> ResultadoDaPreVisualizacaoAsync(
        ModeloFormulario modelo,
        Dictionary<string, object>? respostas = null,
        Dictionary<string, object>? pressupostos = null,
        Dictionary<string, IReadOnlyList<OcorrenciaRecebida>?>? grupos = null)
    {
        _repository.ObterPorIdParaLeituraAsync(modelo.Id, Arg.Any<CancellationToken>()).Returns(modelo);
        return PreVisualizarModeloFormularioQueryHandler.Handle(
            new PreVisualizarModeloFormularioQuery(modelo.Id, new(Json(respostas), null, Json(pressupostos), grupos)),
            _repository, _dados, _cadastro, CancellationToken.None);
    }

    private static Dictionary<string, JsonElement>? Json(Dictionary<string, object>? valores) =>
        valores?.ToDictionary(static v => v.Key, static v => JsonSerializer.SerializeToElement(v.Value), StringComparer.Ordinal);

    private static ModeloFormulario Modelo(
        IReadOnlyList<ItemDoModelo> itens,
        IReadOnlyList<TermoDoModelo>? termos = null,
        IReadOnlyList<string>? pressupostos = null,
        Dictionary<string, IReadOnlyCollection<string>>? derivacoes = null,
        IReadOnlyList<GrupoDoModelo>? grupos = null)
    {
        Kernel.Results.Result<ModeloFormulario> modelo = ModeloFormulario.Criar(
            "HABILITACAO_MEDICINA", new DescritivoDoModelo("Habilitação", null, null), DeOutraFaseObrigatoria,
            new ConteudoDoModelo("Habilitação", [Dados, Revisao], itens, termos ?? [], pressupostos ?? [], grupos ?? []),
            derivacoes is null ? DadosCalculadosDoCatalogo.Nenhum : DadosCalculadosDoCatalogo.De(derivacoes.Select(static d => new DadoCalculadoDoCatalogo(d.Key, d.Key, "INSCRICAO", d.Value))));
        modelo.IsSuccess.Should().BeTrue(modelo.Error?.Message);
        return modelo.Value!;
    }

    private static ItemDoModelo Item(string dado, int ordem, TipoDeCampo tipo = TipoDeCampo.SimOuNao, PredicadoDnf? exibicao = null) =>
        new(dado, ordem, "DADOS", new ApresentacaoDoCampo(dado, tipo), null, new RegrasDoCampo(exibicao, Obrigatoriedade.Sempre, []));

    private static ItemDoModelo Subitem(string dado, int ordem, PredicadoDnf? exibicao = null) =>
        new(dado, ordem, null, new ApresentacaoDoCampo(dado, TipoDeCampo.SimOuNao), null, new RegrasDoCampo(exibicao, Obrigatoriedade.Sempre, []));

    private static PredicadoDnf Quando(string dado, object valor) =>
        PredicadoDnf.CriarDeCondicoesAgrupadas([(0, CondicaoDnf.Criar(dado, Operador.Igual, JsonSerializer.SerializeToElement(valor)).Value!)]).Value!;

    private static GrupoDoModelo ComposicaoFamiliar(int minimo, int maximo) => new(
        "COMPOSICAO_FAMILIAR", 1, "DADOS", "Composição familiar", new OcorrenciasDoGrupo(minimo, maximo, IncluiCandidato: false),
        new ExibicaoEObrigatoriedade(null, Obrigatoriedade.Sempre),
        [Subitem("TRABALHA_NO_CAMPO", 0), Subitem("DECLARACAO_RURAL", 1, exibicao: Quando("TRABALHA_NO_CAMPO", true))]);

    private static IReadOnlyList<OcorrenciaRecebida> TrabalhaNoCampoEDeixaDeTrabalhar() =>
    [
        new OcorrenciaRecebida("m1", Json(new() { ["TRABALHA_NO_CAMPO"] = true })),
        new OcorrenciaRecebida("m2", Json(new() { ["TRABALHA_NO_CAMPO"] = false })),
    ];

    private static DadoCandidato CorComAmarelaDesativada()
    {
        DadoCandidato cor = Declarado("COR_RACA", TipoDoDado.Opcao, FonteValoresDado.Catalogo);
        cor.AdicionarValorDominio("PRETA", "Preta", 0, ativo: true).IsSuccess.Should().BeTrue();
        cor.AdicionarValorDominio("AMARELA", "Amarela", 1, ativo: false).IsSuccess.Should().BeTrue();
        return cor;
    }

    private static DadoCandidato Declarado(string codigo, TipoDoDado dominio = TipoDoDado.SimOuNao, FonteValoresDado? fonte = null) =>
        CriacaoDoDado.CriarDoAdministrador(
            new DescritivoDoDado(codigo, codigo, "Descrição do dado."),
            new DefinicaoDoDado(dominio, QuantidadeDeValores.ValorUnico, fonte, null, "INSCRICAO", EscopoDado.Candidato, ClassificacaoDeProtecao.Pessoal, Finalidade, Hipotese)).Value!;
}
