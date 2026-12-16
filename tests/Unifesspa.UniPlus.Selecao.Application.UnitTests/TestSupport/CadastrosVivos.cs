namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;

using System.Collections.Concurrent;
using System.Text.Json;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Cadastros de Configuração como os testes de outro assunto precisam vê-los: contendo os
/// códigos que as regras e os processos destes cenários referenciam.
/// </summary>
/// <remarks>
/// <para>O gate de conformidade legal recusa publicar sob regra que referencia cadastro
/// inexistente. Sem estes dublês, todo teste de publicação passaria a falhar por um motivo
/// alheio ao que ele investiga; o teste que investiga a referência configura o leitor por
/// conta própria.</para>
/// <para>Sem argumento, cada método devolve o catálogo com os códigos que esta suíte usa —
/// listados abaixo, para que o dublê não precise adivinhar. Um cenário que dependa de outro
/// código o declara na chamada, e é o próprio teste que fica dizendo o que o cadastro tem.</para>
/// </remarks>
internal static class CadastrosVivos
{
    private static readonly ConcurrentDictionary<string, Guid> Identidades = new(StringComparer.Ordinal);

    private static readonly string[] ModalidadesDaSuite = ["AC", "LB_PPI", "LB_Q", "LB_EP"];
    private static readonly string[] TiposDocumentoDaSuite = ["LAUDO_MEDICO"];
    private static readonly string[] TiposEtapaDaSuite = ["PROVA_OBJETIVA", "ENTREVISTA", "ETAPA_NAO_OFERTADA"];
    private static readonly string[] TiposDeficienciaDaSuite = ["DEFICIENCIA_VISUAL", "TEA"];
    private static readonly string[] RegrasDesempateDaSuite = ["IDADE_MAIOR", "MAIOR_NOTA_REDACAO"];

    public static IModeloDeDocumentoAtivoReader ModelosAtivos() => Substitute.For<IModeloDeDocumentoAtivoReader>();

    public static ITipoDeficienciaReader TiposDeficiencia(params string[] codigos)
    {
        string[] vivos = codigos.Length == 0 ? TiposDeficienciaDaSuite : codigos;
        ITipoDeficienciaReader reader = Substitute.For<ITipoDeficienciaReader>();
        reader.ListarVivosAsync(Arg.Any<CancellationToken>())
            .Returns([.. vivos.Select(TipoDeficiencia)]);
        return reader;
    }

    public static TipoDeficienciaView TipoDeficiencia(string codigo) =>
        new(IdentidadeDe(codigo), codigo, codigo, $"Descrição de {codigo}", null);

    /// <summary>
    /// Catálogo de regras de desempate contendo os códigos que os cenários citam. O
    /// predicado cita só o código; a versão é irrelevante para a conferência.
    /// </summary>
    public static IRegraCatalogoReader RegrasDesempate(params string[] codigos)
    {
        string[] vivas = codigos.Length == 0 ? RegrasDesempateDaSuite : codigos;
        IRegraCatalogoReader reader = Substitute.For<IRegraCatalogoReader>();
        reader.ListarPorTipoAsync(TipoRegra.CriterioDesempate, Arg.Any<CancellationToken>())
            .Returns([.. vivas.Select(RegraDesempate)]);
        return reader;
    }

    private static RegraCatalogo RegraDesempate(string codigo)
    {
        // declaracao_da_regra precisa ser objeto e invariantes precisa ser array — a factory
        // recusa qualquer outra forma, e um dublê que devolvesse null aqui só apareceria
        // como NullReferenceException lá adiante, na conferência.
        using JsonDocument esquema = JsonDocument.Parse("{}");
        using JsonDocument invariantes = JsonDocument.Parse("[]");

        return RegraCatalogo.Criar(
            codigo,
            "v1",
            TipoRegra.CriterioDesempate,
            esquema.RootElement.Clone(),
            invariantes.RootElement.Clone(),
            "Regra de teste");
    }

    public static IModalidadeReader Modalidades(params string[] codigos)
    {
        string[] vivos = codigos.Length == 0 ? ModalidadesDaSuite : codigos;
        IModalidadeReader reader = Substitute.For<IModalidadeReader>();
        reader.ObterVivaPorCodigoAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => Array.Exists(vivos, c => c == call.Arg<string>())
                ? Modalidade(call.Arg<string>())
                : null);
        reader.ListarVivosAsync(Arg.Any<CancellationToken>())
            .Returns(Array.ConvertAll(vivos, Modalidade));
        reader.ListarVivosPorCodigosAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns(call => vivos.Where(codigo => call.Arg<IReadOnlyCollection<string>>().Contains(codigo)).Select(Modalidade).ToArray());
        return reader;
    }

    /// <summary>O catálogo de dados com os dois cujos valores são modalidades: a de concorrência e o grupo da convocação.</summary>
    public static IDadoCandidatoReader CatalogoDeDados()
    {
        IDadoCandidatoReader reader = Substitute.For<IDadoCandidatoReader>();
        reader.ListarAsync(Arg.Any<CancellationToken>()).Returns(CatalogoDoConjuntoBasico.Com(DadosDeModalidade()));
        return reader;
    }

    /// <summary>A modalidade de concorrência e o grupo em que o candidato foi convocado, como o seed os publica.</summary>
    public static IReadOnlyList<DadoCandidatoView> DadosDeModalidade() =>
    [
        DadoDeModalidade("MODALIDADE", "INSCRICAO", "REGRA_DE_CALCULO:MODALIDADE"),
        DadoDeModalidade("MODALIDADE_CONVOCACAO", "RESULTADO_FINAL", "CLASSIFICACAO:MODALIDADE_CONVOCACAO"),
    ];

    private static DadoCandidatoView DadoDeModalidade(string codigo, string pontoResolucao, string binding) => new(
        IdentidadeDe(codigo), codigo, codigo, "Descrição do dado.", CodigoComRotulo<TipoDoDado>.De(TipoDoDado.Opcao), CodigoComRotulo<OrigemDado>.De(OrigemDado.Calculado), CodigoComRotulo<QuantidadeDeValores>.De(codigo == "MODALIDADE" ? QuantidadeDeValores.VariosValores : QuantidadeDeValores.ValorUnico), null,
        pontoResolucao, binding, null, CodigoComRotulo<FonteValoresDado>.De(FonteValoresDado.Modalidade), Ativo: true, ClassificacaoProtecao: CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("PESSOAL")), HipoteseLegal: CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)), FinalidadeTratamento: ProtecaoDoDadoDeTeste.Finalidade, ProtecaoAprovada: true)
    { Dependencias = [] };

    public static ITipoDocumentoReader TiposDocumento(params string[] codigos)
    {
        string[] vivos = codigos.Length == 0 ? TiposDocumentoDaSuite : codigos;
        ITipoDocumentoReader reader = Substitute.For<ITipoDocumentoReader>();
        reader.ObterVivoPorCodigoAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => Array.Exists(vivos, c => c == call.Arg<string>())
                ? TipoDocumento(call.Arg<string>())
                : null);
        reader.ListarVivosAsync(Arg.Any<CancellationToken>())
            .Returns(Array.ConvertAll(vivos, TipoDocumento));
        return reader;
    }

    public static ITipoEtapaReader TiposEtapa(params string[] codigos)
    {
        string[] vivos = codigos.Length == 0 ? TiposEtapaDaSuite : codigos;
        ITipoEtapaReader reader = Substitute.For<ITipoEtapaReader>();
        reader.ObterAtivoPorCodigoAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => Array.Exists(vivos, c => c == call.Arg<string>())
                ? TipoEtapa(call.Arg<string>())
                : null);
        reader.ListarAtivosAsync(Arg.Any<CancellationToken>())
            .Returns(Array.ConvertAll(vivos, TipoEtapa));
        return reader;
    }

    public static ModalidadeView Modalidade(string codigo) =>
        new(IdentidadeDe(codigo), codigo, ModalidadesNoCadastroDeTeste.NomeDe(codigo), null, "COTA_RESERVADA", "DENTRO_DA_RESERVA_LEGAL", null, null, null, null, null, PredicadoDnf.CriarDeCondicoesAgrupadas([]).Value!, null, null);

    public static TipoDocumentoView TipoDocumento(string codigo) =>
        new(IdentidadeDe(codigo), codigo, "Documento", "OUTROS", new(ClassificacaoDeProtecao.Pessoal, "Comprovação documental do candidato.", "CUMPRIMENTO_OBRIGACAO_LEGAL", true), new([new("PDF", "PDF")], 10_485_760));

    /// <summary>
    /// Tipo de etapa vivo que admite qualquer caráter, por ser o caso comum dos cenários de
    /// outro assunto. Quem testa a classificação de caráter declara os sinalizadores explicitamente.
    /// </summary>
    public static TipoEtapaView TipoEtapa(string codigo) =>
        TipoEtapaViewDeTeste.Com(IdentidadeDe(codigo), codigo).Construir();

    /// <summary>
    /// Identidade que o cadastro atribui a um código, estável por código dentro da suíte.
    /// </summary>
    /// <remarks>
    /// O código identifica uma linha, e a linha tem uma identidade só: dois pedidos do mesmo
    /// código precisam devolver o mesmo identificador, ou o dublê representa um cadastro
    /// impossível. A avaliação de conformidade decide por identidade, e um cenário montado
    /// sobre identidades sorteadas reprovaria o que o cadastro aprova.
    /// </remarks>
    public static Guid IdentidadeDe(string codigo) =>
        Identidades.GetOrAdd(codigo, static _ => Guid.CreateVersion7());
}
