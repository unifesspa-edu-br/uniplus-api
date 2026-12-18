namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Configuracao.Application.Commands.DadosCandidato;
using Unifesspa.UniPlus.Configuracao.Application.UnitTests.Cenarios;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;

public sealed class RegrasPadraoComListaVaziaGravadaTests
{
    [Fact]
    public void Conferir_RegraGravada_AceitaERecusaCondicaoAlterada()
    {
        (DadoCandidato derivado, CatalogoDeDados catalogo) = Dados();
        derivado.ConferirRegrasPadrao(RegraPadraoLida.DasGravadas(derivado.RegrasPadrao), catalogo).IsSuccess.Should().BeTrue();
        IReadOnlyList<FieldError> erros = derivado.ConferirRegrasPadrao(Regras(Operador.NenhumDe), catalogo).Errors;
        erros.Should().Contain(e => e.Field == "regras[0].quando[0][0].valor" && e.Error.Message == "Informe ao menos um valor.");
    }

    [Fact]
    public void Conferir_OutroDadoComListaVazia_Recusa()
    {
        (DadoCandidato derivado, CatalogoDeDados catalogo) = Dados();
        derivado.ConferirRegrasPadrao(Regras(Operador.AlgumDe, "OUTRO"), catalogo).Errors
            .Should().Contain(e => e.Field == "regras[0].quando[0][0].valor" && e.Error.Message == "Informe ao menos um valor.");
    }

    [Fact]
    public void AlterarDefinicao_RegraGravadaComListaVazia_AceitaOutraFinalidade()
    {
        (DadoCandidato derivado, CatalogoDeDados catalogo) = Dados();
        DefinicaoDoDado definicao = CatalogoDeDadosBuilder.Definicao(TipoDoDado.SimOuNao, finalidade: "Outra finalidade.");
        derivado.AlterarDefinicao(definicao with { Cardinalidade = default }, catalogo).IsSuccess.Should().BeTrue();
        derivado.ConferirRegrasPadrao(Regras(Operador.NenhumDe), catalogo).IsFailure.Should().BeTrue();
    }

    [Fact]
    public void ConferirCitacoes_RegraGravadaComListaVazia_AceitaAlteracaoSemQuebra()
    {
        (_, CatalogoDeDados antes) = Dados();
        (_, CatalogoDeDados depois) = Dados();
        DefinicaoDoDado definicao = CatalogoDeDadosBuilder.Definicao(TipoDoDado.Opcao, FonteValoresDado.Catalogo, finalidade: "Outra finalidade.");
        depois.Dados.Single(d => d.Codigo == "OPCAO").AlterarDefinicao(definicao, depois).IsSuccess.Should().BeTrue();
        ConferenciaDasCitacoesDoDado.Conferir("OPCAO", antes, depois, [], []).Should().BeEmpty();
        ValidadorRegrasPadrao.ConferirCitacoesDoPedido(null, Regras(Operador.AlgumDe), depois)
            .Should().Contain(e => e.Error.Message == "Informe ao menos um valor.");
    }

    private static (DadoCandidato, CatalogoDeDados) Dados()
    {
        DadoCandidato opcao = CatalogoDeDadosBuilder.Declarado("OPCAO", TipoDoDado.Opcao, FonteValoresDado.Catalogo);
        opcao.AdicionarValorDominio("A", "A", 0, ativo: true).IsSuccess.Should().BeTrue();
        DadoCandidato derivado = CriacaoDoDado.CriarDerivadoDoAdministrador(new DescritivoDoDado("DERIVADO", "Derivado", "Descrição"),
            CatalogoDeDadosBuilder.Definicao(TipoDoDado.SimOuNao) with { Cardinalidade = default }).Value!;
        using Contexto contexto = new();
        contexto.Entry(derivado).Property(d => d.RegrasPadrao).CurrentValue = [RegraDerivacao.CriarBooleana(Predicado(Operador.AlgumDe))];
        DadoCandidato outro = CatalogoDeDadosBuilder.Declarado("OUTRO", TipoDoDado.Opcao, FonteValoresDado.Catalogo);
        outro.AdicionarValorDominio("A", "A", 0, ativo: true).IsSuccess.Should().BeTrue();
        return (derivado, new([opcao, outro, derivado], []));
    }

    private static IReadOnlyList<RegraPadraoLida> Regras(Operador operador, string dado = "OPCAO") =>
        RegraPadraoLida.DasGravadas([RegraDerivacao.CriarBooleana(Predicado(operador, dado))]);

    private static PredicadoDnf Predicado(Operador operador, string dado = "OPCAO") => PredicadoDnf.CriarDeCondicoesAgrupadas(
        [(0, CondicaoDnf.Criar(dado, operador, JsonSerializer.SerializeToElement(Array.Empty<string>())).Value!)]).Value!;

    private sealed class Contexto : UniPlusDbContext
    {
        public Contexto() : base(new DbContextOptionsBuilder<Contexto>().UseNpgsql("Host=localhost;Database=teste").UseSnakeCaseNamingConvention().Options) { }
        protected override IReadOnlyList<IContribuicaoDoModulo> Contribuicoes { get; } = [new ConfiguracaoContribuicao()];
    }
}
