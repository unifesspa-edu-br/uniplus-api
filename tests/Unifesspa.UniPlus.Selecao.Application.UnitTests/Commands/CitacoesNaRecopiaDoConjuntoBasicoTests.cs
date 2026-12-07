namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class CitacoesNaRecopiaDoConjuntoBasicoTests
{
    private const string Retirado = "DADO_RETIRADO";

    [Fact]
    public async Task Publicar_RecopiaRetiraDadoCitado_RecusaTodasAsCitacoesSemPersistir()
    {
        ProcessoSeletivo processo = Processo();
        ServicosDoCongelamentoDeTeste servicos = ServicosDoCongelamentoDeTeste.Para(processo).ComCatalogoDeDados(Catalogo());
        (Result resposta, IEnumerable<object> eventos) = await servicos.PublicarAsync(processo.Id);
        FieldError[] recusas = [.. resposta.Errors.Where(static erro => erro.Error.Code == GrafoFormularioErrorCodes.CitaDadoNaoConhecido)];
        recusas.Should().HaveCount(2);
        recusas.Select(static erro => erro.Field).Should().Equal(
            "/formularios/0/itens/36/exibicao/0/0/codigoDoDado", "/formularios/0/itens/37/exibicao/0/0/codigoDoDado");
        eventos.Should().BeEmpty();
        await servicos.UnitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
        servicos.UnitOfWork.Received(1).DescartarAlteracoesNaoSalvas();
    }

    private static ProcessoSeletivo Processo()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo", out _);
        DadoColetado retirado = DadoColetadoDeTeste.Coletando(Retirado, ConjuntoBasicoDaInscricao.Itens.Count)
            .NaSecao(ConjuntoBasicoDaInscricao.CodigoDaSecao).Construir();
        DadoColetado[] itens = [.. FormularioDeTeste.DadosBasicosDeAntesDosDadosDeGenero(), retirado,
            Citante("PRIMEIRO", 100), Citante("SEGUNDO", 101)];
        processo.DefinirDadosColetados(PapelDoFormularioDeTeste.Inscricao, itens).IsSuccess.Should().BeTrue();
        return processo;
    }

    private static DadoColetado Citante(string codigo, int ordem) => DadoColetadoDeTeste.Coletando(codigo, ordem)
        .NaSecao(FormularioDeTeste.Secao).ExibidoQuando(ExibicaoDeTeste.Quando(Retirado, Operador.Igual, true)).Construir();

    private static IDadoCandidatoReader Catalogo()
    {
        DadoCandidatoView baseDoDado = CatalogoDoConjuntoBasico.Dados.Single(static dado => dado.Codigo == "DESEJA_NOME_SOCIAL");
        IDadoCandidatoReader leitor = Substitute.For<IDadoCandidatoReader>();
        leitor.ListarAsync(Arg.Any<CancellationToken>()).Returns(CatalogoDoConjuntoBasico.Com([
            baseDoDado with { Codigo = Retirado }, baseDoDado with { Codigo = "PRIMEIRO" }, baseDoDado with { Codigo = "SEGUNDO" }]));
        return leitor;
    }
}
