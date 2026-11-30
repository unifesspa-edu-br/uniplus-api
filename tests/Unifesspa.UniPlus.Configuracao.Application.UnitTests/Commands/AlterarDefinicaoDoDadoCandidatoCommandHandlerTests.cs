namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.DadosCandidato;
using Unifesspa.UniPlus.Configuracao.Application.UnitTests.Cenarios;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// A alteração da definição do dado do administrador carrega o catálogo só depois de achar o dado,
/// confere o que o dado aceita antes de ler modelos e modalidades e grava quando nada deixa de
/// valer. A recusa de cada citação que deixa de valer é da conferência das citações.
/// </summary>
public sealed class AlterarDefinicaoDoDadoCandidatoCommandHandlerTests
{
    private const string Finalidade = CatalogoDeDadosBuilder.Finalidade;

    private readonly IDadoCandidatoRepository _dados = Substitute.For<IDadoCandidatoRepository>();
    private readonly IPrecedenciaFaseRepository _precedencias = Substitute.For<IPrecedenciaFaseRepository>();
    private readonly IModeloFormularioRepository _modelos = Substitute.For<IModeloFormularioRepository>();
    private readonly IModalidadeRepository _modalidades = Substitute.For<IModalidadeRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly CatalogoDeDados _catalogo = new CatalogoDeDadosBuilder().Construir();
    private readonly AlteracaoConferidaDoDado _alteracoes;

    public AlterarDefinicaoDoDadoCandidatoCommandHandlerTests()
    {
        _alteracoes = new AlteracaoConferidaDoDado(_dados, _precedencias, _modelos, _modalidades, _unitOfWork);

        _dados.ListarTodosAsync(Arg.Any<CancellationToken>()).Returns([.. _catalogo.Dados]);
        _dados.ObterPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(chamada => _catalogo.Dados.SingleOrDefault(f => f.Id == chamada.ArgAt<Guid>(0)));
        _precedencias.ListarVivasAsync(Arg.Any<CancellationToken>()).Returns([]);
        _modelos.ListarTodosAsync(Arg.Any<CancellationToken>()).Returns([CitacoesDoDadoBuilder.ModeloComCertificado()]);
        _modalidades.ListarVivasAsync(Arg.Any<CancellationToken>()).Returns([CitacoesDoDadoBuilder.ModalidadeQueCitaOptou()]);
    }

    [Fact(DisplayName = "Alteração que não deixa de valer nenhuma citação é gravada")]
    public async Task Handle_SemCitacaoQuebrada_Grava()
    {
        Result resultado = await AlterarAsync("CERTIFICADO", Definicao("SIM_OU_NAO", ponto: "HABILITACAO"));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
        _unitOfWork.DidNotReceive().DescartarAlteracoesNaoSalvas();
    }

    [Fact(DisplayName = "Dado inexistente não carrega o catálogo, e definição recusada pelo próprio dado não carrega modelos nem modalidades")]
    public async Task Handle_RecusaDoProprioDado_NaoCarregaModelosNemModalidades()
    {
        Result inexistente = await AlterarAsync(Guid.NewGuid(), Definicao("SIM_OU_NAO"));
        await _dados.DidNotReceive().ListarTodosAsync(Arg.Any<CancellationToken>());
        Result invalida = await AlterarAsync("CERTIFICADO", Definicao("FOO"));

        inexistente.Error!.Code.Should().Be(DadoCandidatoErrorCodes.NaoEncontrado);
        invalida.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(DadoCandidatoErrorCodes.DominioInvalido);
        await _modelos.DidNotReceive().ListarTodosAsync(Arg.Any<CancellationToken>());
        await _modalidades.DidNotReceive().ListarVivasAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O agregado altera a definição enviando só os eixos que todo tipo exige")]
    public async Task Handle_AgregadoSemOsEixosOpcionais_Grava()
    {
        Result resultado = await AlterarAsync("CATEGORIAS_RENDA", new DefinicaoDoDadoInput("INSCRICAO", "PESSOAL", Finalidade, "CUMPRIMENTO_OBRIGACAO_LEGAL"));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
    }

    [Fact(DisplayName = "Classificação e hipótese legal fora do vocabulário são recusadas no próprio campo, como fora do vocabulário")]
    public async Task Handle_TokenInvalidoDeProtecao_RecusaForaDoVocabulario()
    {
        Result resultado = await AlterarAsync(
            "CERTIFICADO", Definicao("SIM_OU_NAO") with { ClassificacaoProtecao = "SENSIVELL", HipoteseLegal = "NAO_EXISTE" });

        resultado.Errors.Should().HaveCount(2).And.OnlyContain(static e => e.Error.Message.Contains("fora do vocabulário", StringComparison.Ordinal));
        resultado.Errors.Select(static e => e.Field).Should().BeEquivalentTo("classificacaoProtecao", "hipoteseLegal");
    }

    [Fact(DisplayName = "Fonte e formato desconhecidos acumulam suas recusas")]
    public async Task Handle_FonteEFormatoDesconhecidos_AcumulaRecusas()
    {
        Result resultado = await AlterarAsync(
            "CERTIFICADO", Definicao("SIM_OU_NAO") with { FonteValores = "INEXISTENTE", Formato = "INEXISTENTE" });

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("fonteValores", DadoCandidatoErrorCodes.FonteValoresInvalida),
            ("formato", DadoCandidatoErrorCodes.FormatoInvalido));
    }

    [Theory(DisplayName = "Alteração: eixo vazio ou só espaços é não informado e o desconhecido é inválido, como no cadastro")]
    [InlineData("dominio", "", DadoCandidatoErrorCodes.DominioObrigatorio)]
    [InlineData("dominio", "  ", DadoCandidatoErrorCodes.DominioObrigatorio)]
    [InlineData("dominio", "BOOL", DadoCandidatoErrorCodes.DominioInvalido)]
    [InlineData("cardinalidade", " ", DadoCandidatoErrorCodes.CardinalidadeObrigatoria)]
    [InlineData("cardinalidade", "MUITOS", DadoCandidatoErrorCodes.CardinalidadeInvalida)]
    [InlineData("escopo", "", DadoCandidatoErrorCodes.EscopoObrigatorio)]
    [InlineData("escopo", "TODOS", DadoCandidatoErrorCodes.EscopoInvalido)]
    [InlineData("classificacaoProtecao", "", DadoCandidatoErrorCodes.ClassificacaoProtecaoObrigatoria)]
    [InlineData("classificacaoProtecao", "SENSIVELL", DadoCandidatoErrorCodes.ClassificacaoProtecaoInvalida)]
    [InlineData("hipoteseLegal", " ", DadoCandidatoErrorCodes.HipoteseLegalObrigatoria)]
    [InlineData("hipoteseLegal", "NAO_EXISTE", DadoCandidatoErrorCodes.HipoteseLegalInvalida)]
    public async Task Handle_TokenDoEixo_RecusaComoNoCadastro(string campo, string token, string codigo)
    {
        DefinicaoDoDadoInput definicao = campo switch
        {
            "dominio" => Definicao("SIM_OU_NAO") with { Dominio = token },
            "cardinalidade" => Definicao("SIM_OU_NAO") with { Cardinalidade = token },
            "escopo" => Definicao("SIM_OU_NAO") with { Escopo = token },
            "classificacaoProtecao" => Definicao("SIM_OU_NAO") with { ClassificacaoProtecao = token },
            _ => Definicao("SIM_OU_NAO") with { HipoteseLegal = token },
        };

        Result resultado = await AlterarAsync("CERTIFICADO", definicao);

        resultado.Errors.Should().ContainSingle().Which.Should().Match<FieldError>(e => e.Field == campo && e.Error.Code == codigo);
    }

    [Fact(DisplayName = "Alteração: códigos com espaços nas pontas são recusados")]
    public async Task Handle_CodigosComEspacos_Recusa()
    {
        Result resultado = await AlterarAsync("CERTIFICADO", Definicao(" SIM_OU_NAO ", cardinalidade: " VALOR_UNICO ", ponto: "HABILITACAO", escopo: " CANDIDATO "));

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("dominio", DadoCandidatoErrorCodes.DominioInvalido),
            ("cardinalidade", DadoCandidatoErrorCodes.CardinalidadeInvalida),
            ("escopo", DadoCandidatoErrorCodes.EscopoInvalido));
    }

    [Fact(DisplayName = "Alteração do agregado: eixo que o tipo infere, enviado vazio, é não informado e não é recusado")]
    public async Task Handle_AgregadoComEixosVazios_Grava()
    {
        Result resultado = await AlterarAsync(
            "CATEGORIAS_RENDA",
            new DefinicaoDoDadoInput("INSCRICAO", "PESSOAL", Finalidade, "CUMPRIMENTO_OBRIGACAO_LEGAL", "", "", " ", "", ""));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
    }

    private Task<Result> AlterarAsync(string codigo, DefinicaoDoDadoInput definicao) =>
        AlterarAsync(_catalogo.Dados.Single(f => f.Codigo == codigo).Id, definicao);

    private Task<Result> AlterarAsync(Guid id, DefinicaoDoDadoInput definicao) =>
        AlterarDefinicaoDoDadoCandidatoCommandHandler.Handle(
            new AlterarDefinicaoDoDadoCandidatoCommand(id, definicao), _alteracoes, CancellationToken.None);

    private static DefinicaoDoDadoInput Definicao(
        string dominio, string? cardinalidade = "VALOR_UNICO", string? fonte = null, string ponto = "INSCRICAO", string escopo = "CANDIDATO") =>
        new(ponto, "PESSOAL", Finalidade, "CUMPRIMENTO_OBRIGACAO_LEGAL", dominio, cardinalidade, fonte, null, escopo);
}
