namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ExigenciasDoLugarDaBancaTests
{
    private static readonly Guid Fase = Guid.CreateVersion7();
    private static readonly Guid Etapa = Guid.CreateVersion7();

    private static readonly DocumentoExigido RendaDaFase = Exigencia("RENDA", Fase, null);
    private static readonly DocumentoExigido PessoalDaFase = Exigencia("PESSOAL", Fase, null);
    private static readonly DocumentoExigido RendaDaEtapa = Exigencia("RENDA", Fase, Etapa);
    private static readonly DocumentoExigido PessoalDaEtapa = Exigencia("PESSOAL", Fase, Etapa);

    private static readonly ExigenciasDeclaradas Exigencias = new(
        [RendaDaFase, RendaDaEtapa, PessoalDaFase, PessoalDaEtapa,
            Exigencia("RENDA", Fase, Guid.CreateVersion7()), Exigencia("RENDA", Guid.CreateVersion7(), null)], []);

    [Fact]
    public void DaFase_SemCategoriaAtendida_TrazTodasAsDaFaseForaDasEtapas() =>
        ExigenciasDoLugarDaBanca.DaFase(Exigencias, Fase, []).Should().Equal(RendaDaFase, PessoalDaFase);

    [Fact]
    public void DaFase_ComCategoriaAtendida_TrazSoAsDaCategoria() =>
        ExigenciasDoLugarDaBanca.DaFase(Exigencias, Fase, ["RENDA"]).Should().Equal(RendaDaFase);

    [Fact]
    public void DaEtapa_TrazTodasAsDaEtapa() =>
        ExigenciasDoLugarDaBanca.DaEtapa(Exigencias, Etapa).Should().Equal(RendaDaEtapa, PessoalDaEtapa);

    private static DocumentoExigido Exigencia(string categoria, Guid fase, Guid? etapa) => new DocumentoExigidoBuilder()
        .ComTipo(new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), "DOC", "Documento", categoria, ProtecaoDoDocumentoDeTeste.Pessoal))
        .ComMomento(new MomentoDaExigencia(fase, etapa, FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao)))
        .Construir();
}
