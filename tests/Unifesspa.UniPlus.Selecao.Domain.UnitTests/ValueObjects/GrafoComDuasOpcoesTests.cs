namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.OfertasDeCurso;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class GrafoComDuasOpcoesTests
{
    [Fact]
    public void Construir_ProcessoSemCitacaoDaSegundaOpcao_PreservaGrafo()
    {
        ProcessoSeletivo processo = NovoProcesso();
        processo.DefinirItens([DadoColetadoDeTeste.Coletando("PCD", 0).Construir()], papel: PapelDoFormularioDeTeste.Habilitacao).IsSuccess.Should().BeTrue();
        processo.DefinirDistribuicaoVagas([Oferta(OfertaCursoDeTeste.Medicina), Oferta(OfertaCursoDeTeste.Pedagogia)], DadosDeModalidadeDeTeste.DoCatalogo).IsSuccess.Should().BeTrue();
        processo.DefinirOpcoesDeCurso(new OpcoesDeCursoDoProcesso(2, false)).IsSuccess.Should().BeTrue();
        Result<GrafoDependenciaConjunta> resultado = CitacoesDosFormularios.ConstruirGrafoDependencia(processo.Declaracao());
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        ConferirGrafo(resultado.Value!);
    }

    private static void ConferirGrafo(GrafoDependenciaConjunta grafo)
    {
        ParteDaConfiguracao campo = new(TipoDeParteDaConfiguracao.Campo, "PCD");
        ParteDaConfiguracao dado = new(TipoDeParteDaConfiguracao.Dado, "PCD");
        ParteDaConfiguracao modalidade = new(TipoDeParteDaConfiguracao.Dado, "MODALIDADE");
        grafo.Partes.Should().Equal(campo, dado, modalidade);
        grafo.Dependencias.Should().Equal(new DependenciaEntrePartes(MotivoDaDependencia.InformaDado, campo, dado),
            new DependenciaEntrePartes(MotivoDaDependencia.CalculaDado, dado, modalidade));
        grafo.OrdemDeColeta.Should().Equal(campo, dado, modalidade);
    }

    private static ProcessoSeletivo NovoProcesso() => ProcessoSeletivo.Criar("Processo", TiposDeProcessoDeTeste.Sisu,
        OrigemCandidatos.ImportacaoExterna, Guid.NewGuid(), UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!,
        LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, IdentificadoresDeTeste.Novo());

    private static ConfiguracaoDistribuicaoVagas Oferta(CopiaDaOfertaDeCurso curso)
    {
        PredicadoDnf condicao = PredicadoDnf.CriarDeCondicoesAgrupadas(
            [(0, CondicaoDnf.Criar("PCD", Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!)]).Value!;
        ModalidadeSelecionada ampla = ModalidadeSelecionada.Criar(ModalidadesNoCadastroDeTeste.Da("AC", NaturezaLegalModalidade.Ampla,
            ComposicaoVagasModalidade.RestanteDasVagasOfertadas) with
        { RegraDeAplicabilidade = condicao }, 10).Value!;
        return ConfiguracaoDistribuicaoVagas.Criar(Guid.CreateVersion7(),
            new DistribuicaoDeVagasDeclarada { VagasOfertadasBase = 10, PercentualDaReservaLegal = 1m, RegraDeDistribuicao = ReferenciaRegra.De(RegraDeDistribuicaoDeVagas.Institucional.Codigo(), "v1", new string('a', 64)), Modalidades = [ampla] },
            new DadosDaOfertaNoCadastro { OfertaCurso = curso }).Value!;
    }
}
