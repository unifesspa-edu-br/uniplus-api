namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A recusa dos dados coletados é por dado: cada dado que o catálogo deixou de aceitar e cada campo sem valor para
/// oferecer é uma causa própria, na ordem do formulário, e os valores se resolvem sobre os dados que ainda se coletam.
/// </summary>
public sealed class RecusasPorDadoNaColetaDoCongelamentoTests
{
    private const string NaoMaisDeclarado = "ProcessoSeletivo.DadoColetadoNaoMaisDeclarado";
    private const string SemValoresOfertados = "ProcessoSeletivo.DadoColetadoSemValoresOfertados";

    [Fact(DisplayName = "Um dado reclassificado e um campo de seleção sem valores recusam juntos, nessa ordem")]
    public async Task DadoReclassificadoECampoSemValores_RecusamJuntos()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("PS Recusas por dado");
        processo.DefinirItens([ItemDeSelecao("MODALIDADE", 0), ItemDeSelecao("TIPO_DEFICIENCIA", 1)])
            .IsSuccess.Should().BeTrue();
        ServicosDoCongelamentoDeTeste servicos = ServicosDoCongelamentoDeTeste.Para(processo)
            .ComCatalogoDeDados(Catalogo(ModalidadeDerivada(), TipoDeDeficienciaSemTipoVivo()));

        (Result resposta, IEnumerable<object> eventos) = await servicos.PublicarAsync(processo.Id);

        resposta.Errors.Select(static e => e.Error.Code).Should().Equal(NaoMaisDeclarado, SemValoresOfertados);
        resposta.Errors[0].Error.Message.Should().Contain("'MODALIDADE'");
        resposta.Errors[1].Error.Message.Should().Contain("'TIPO_DEFICIENCIA'");
        eventos.Should().BeEmpty();
        await servicos.NadaFoiGravadoAsync();
    }

    [Fact(DisplayName = "Dois dados reclassificados recusam duas vezes, um por dado, na ordem do formulário")]
    public void DoisDadosReclassificados_RecusamUmaVezCada()
    {
        ProcessoSeletivo processo = NovoProcesso();
        processo.DefinirItens([ItemDeSelecao("MODALIDADE", 0), ItemDeSelecao("TIPO_DEFICIENCIA", 1)], papel: PapelDoFormularioDeTeste.Habilitacao)
            .IsSuccess.Should().BeTrue();
        Dictionary<string, DadoCandidatoView> catalogo = PorCodigo(ModalidadeDerivada(), TipoDeDeficienciaSemTipoVivo() with { Origem = CodigoComRotulo<OrigemDado>.De(OrigemDado.Calculado) });

        Result resultado = ConferenciaDeColetabilidadeDeDados.Conferir(processo, catalogo);

        resultado.Errors.Select(static e => e.Error.Code).Should().Equal(NaoMaisDeclarado, NaoMaisDeclarado);
        resultado.Errors.Select(static e => e.Error.Message).Should().SatisfyRespectively(
            primeira => primeira.Should().Contain("'MODALIDADE'"),
            segunda => segunda.Should().Contain("'TIPO_DEFICIENCIA'"));
    }

    [Fact(DisplayName = "Dois campos de seleção sem valores recusam duas vezes, um por campo, e nenhum deles aparece nos valores")]
    public void DoisCamposSemValores_RecusamUmaVezCada()
    {
        ProcessoSeletivo processo = NovoProcesso();
        processo.DefinirItens([ItemDeSelecao("TIPO_DEFICIENCIA", 0), ItemDeSelecao("OUTRO_TIPO", 1)], papel: PapelDoFormularioDeTeste.Habilitacao)
            .IsSuccess.Should().BeTrue();
        Dictionary<string, DadoCandidatoView> catalogo = PorCodigo(
            TipoDeDeficienciaSemTipoVivo(), TipoDeDeficienciaSemTipoVivo() with { Codigo = "OUTRO_TIPO", Binding = "CAMPO_FORMULARIO:OUTRO_TIPO" });

        Result<IReadOnlyDictionary<string, IReadOnlyList<ValorDominioDeclaradoCongelado>?>> resultado =
            ResolvedorValoresSelecionaveisCongelados.Resolver(processo, catalogo);

        resultado.IsFailure.Should().BeTrue();
        resultado.Errors.Select(static e => e.Error.Code).Should().Equal(SemValoresOfertados, SemValoresOfertados);
        resultado.Errors.Select(static e => e.Error.Message).Should().SatisfyRespectively(
            primeira => primeira.Should().Contain("'TIPO_DEFICIENCIA'"),
            segunda => segunda.Should().Contain("'OUTRO_TIPO'"));
    }

    [Fact(DisplayName = "O campo do dado excluído da resolução não é resolvido, nem lança por faltar no catálogo")]
    public void DadoExcluido_NaoEResolvido()
    {
        ProcessoSeletivo processo = NovoProcesso();
        processo.DefinirItens([ItemDeSelecao("MODALIDADE", 0)], papel: PapelDoFormularioDeTeste.Habilitacao).IsSuccess.Should().BeTrue();

        Result<IReadOnlyDictionary<string, IReadOnlyList<ValorDominioDeclaradoCongelado>?>> resultado =
            ResolvedorValoresSelecionaveisCongelados.Resolver(processo, new Dictionary<string, DadoCandidatoView>(), new HashSet<string> { "MODALIDADE" });

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value.Should().BeEmpty();
    }

    private static ProcessoSeletivo NovoProcesso() => ProcessoSeletivo.Criar(
        "PS Recusas por dado", TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.InscricaoPropria, Guid.NewGuid(),
        UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!,
        LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, IdentificadoresDeTeste.Novo());

    private static Dictionary<string, DadoCandidatoView> PorCodigo(params DadoCandidatoView[] dados) =>
        dados.ToDictionary(static f => f.Codigo, StringComparer.Ordinal);

    private static IDadoCandidatoReader Catalogo(params DadoCandidatoView[] dados)
    {
        IDadoCandidatoReader catalogo = Substitute.For<IDadoCandidatoReader>();
        catalogo.ListarAsync(Arg.Any<CancellationToken>()).Returns(CatalogoDoConjuntoBasico.Com((IReadOnlyList<DadoCandidatoView>)dados));

        return catalogo;
    }

    private static DadoCandidatoView ModalidadeDerivada() => new(
        Id: Guid.CreateVersion7(), Codigo: "MODALIDADE", Nome: "Modalidade de concorrência", Descricao: "Descrição do dado.",
        Dominio: CodigoComRotulo<TipoDoDado>.De(TipoDoDado.Opcao), Origem: CodigoComRotulo<OrigemDado>.De(OrigemDado.Calculado), Cardinalidade: CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.VariosValores), ValoresDominio: null, PontoResolucao: "INSCRICAO",
        Binding: "REGRA_DE_CALCULO:MODALIDADE", ValoresDominioDeclarados: null, FonteValores: CodigoComRotulo<FonteValoresDado>.De(FonteValoresDado.Modalidade), Ativo: true,
        ClassificacaoProtecao: CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("PESSOAL")), HipoteseLegal: CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)),
        FinalidadeTratamento: ProtecaoDoDadoDeTeste.Finalidade, ProtecaoAprovada: true)
    { Dependencias = [] };

    private static DadoCandidatoView TipoDeDeficienciaSemTipoVivo() => new(
        Id: Guid.CreateVersion7(), Codigo: "TIPO_DEFICIENCIA", Nome: "Tipo de deficiência", Descricao: "Descrição do dado.",
        Dominio: CodigoComRotulo<TipoDoDado>.De(TipoDoDado.Opcao), Origem: CodigoComRotulo<OrigemDado>.De(OrigemDado.Declarado), Cardinalidade: CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.VariosValores), ValoresDominio: null, PontoResolucao: "INSCRICAO",
        Binding: "CAMPO_FORMULARIO:TIPO_DEFICIENCIA",
        ValoresDominioDeclarados: [new DadoValorDominioViewItem("TEA", "Transtorno do espectro autista", 0, Ativo: false)],
        FonteValores: CodigoComRotulo<FonteValoresDado>.De(FonteValoresDado.TiposDeDeficiencia), Ativo: true, ClassificacaoProtecao: CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("PESSOAL")), HipoteseLegal: CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)),
        FinalidadeTratamento: ProtecaoDoDadoDeTeste.Finalidade, ProtecaoAprovada: true)
    { Dependencias = [] };

    private static DadoColetado ItemDeSelecao(string codigo, int ordem) =>
        DadoColetadoDeTeste.Coletando(codigo, ordem).DoTipo(TipoDeCampo.EscolhaUnica).ComObrigatoriedade(Obrigatoriedade.Sempre).Construir();
}
