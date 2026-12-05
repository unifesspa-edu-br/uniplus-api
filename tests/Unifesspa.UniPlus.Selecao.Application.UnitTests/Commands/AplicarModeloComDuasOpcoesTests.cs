namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;
using Unifesspa.UniPlus.Kernel.Domain.OfertasDeCurso;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;
using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDaAplicacaoDoModeloDeFormulario;

public sealed class AplicarModeloComDuasOpcoesTests
{
    [Fact]
    public async Task Aplicar_ProcessoComDuasOpcoes_AceitaModalidadeDaSegundaOpcao()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        cenario.Catalogo.Add(cenario.Catalogo.Single(d => d.Codigo == "MODALIDADE") with
        { Codigo = "MODALIDADE_SEGUNDA_OPCAO", Nome = "Modalidade da segunda opção", Binding = "ATRIBUTO_CANDIDATO:MODALIDADE_SEGUNDA_OPCAO" });
        ModalidadeSelecionada ampla = Ofertada("AC", NaturezaLegalModalidade.Ampla, PredicadoDnf.SemClausula);
        cenario.Processo.DefinirDistribuicaoVagas([Oferta(OfertaCursoDeTeste.Medicina, ampla), Oferta(OfertaCursoDeTeste.Pedagogia, ampla)], DadosDeModalidadeDeTeste.DoCatalogo).IsSuccess.Should().BeTrue();
        cenario.Processo.DefinirOpcoesDeCurso(new OpcoesDeCursoDoProcesso(2, false)).IsSuccess.Should().BeTrue();
        VocabularioDeDados.QueOProcessoResolve(cenario.Processo, cenario.Catalogo).Should().Contain("MODALIDADE_SEGUNDA_OPCAO");
        DadoColetadoInput item = ItemQueCita(Item("CERTIFICADO", 0), "MODALIDADE_SEGUNDA_OPCAO", "ALGUM_DE", new[] { "AC" });
        (await cenario.AplicarAsync(Modelo(PapelDoFormularioDeTeste.Inscricao, [item]))).IsSuccess.Should().BeTrue();
    }

    private static ConfiguracaoDistribuicaoVagas Oferta(CopiaDaOfertaDeCurso curso, ModalidadeSelecionada modalidade) =>
        ConfiguracaoDistribuicaoVagas.Criar(Guid.CreateVersion7(),
            new DistribuicaoDeVagasDeclarada { VagasOfertadasBase = 10, PercentualDaReservaLegal = 1m, RegraDeDistribuicao = RegrasDoCatalogoDeTeste.DistribuicaoInstitucional.Referencia(), Modalidades = [modalidade] },
            new DadosDaOfertaNoCadastro { OfertaCurso = curso }).Value!;
}
