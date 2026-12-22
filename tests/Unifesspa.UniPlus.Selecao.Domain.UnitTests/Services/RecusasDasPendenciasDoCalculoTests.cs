namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.OfertasDeCurso;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class RecusasDasPendenciasDoCalculoTests
{
    private static readonly Guid Medicina = Guid.CreateVersion7();
    private static readonly Guid Pedagogia = Guid.CreateVersion7();
    private static readonly Guid OutraPedagogia = Guid.CreateVersion7();
    private static readonly VagasDeclaradas Vagas = new(
        [Oferta(Medicina, OfertaCursoDeTeste.Medicina), Oferta(Pedagogia, OfertaCursoDeTeste.Pedagogia), Oferta(OutraPedagogia, OfertaCursoDeTeste.Pedagogia)],
        new(1, false), false, null, null, null, null);

    [Fact(DisplayName = "Uma recusa por causa, curso e edição, com a quantidade e sem número de inscrição")]
    public void Agrupar_JuntaPorCausaCursoEEdicao()
    {
        IReadOnlyList<DomainError> recusas = RecusasDasPendenciasDoCalculo.Agrupar(
        [
            Pendencia(CausaDaPendenciaDoCalculo.ConflitoDoInep, 90000001, Medicina, "2025"), Pendencia(CausaDaPendenciaDoCalculo.ConflitoDoInep, 90000002, Medicina, "2025"),
            Pendencia(CausaDaPendenciaDoCalculo.ConflitoDoInep, 90000001, Medicina, "2024"), Pendencia(CausaDaPendenciaDoCalculo.NotaAusente, 90000003, Medicina, null),
        ], Vagas);

        recusas.Should().Equal(
            new DomainError(CalculoDaClassificacaoErrorCodes.ConflitoDoInepPendente, "Medicina, ENEM 2025: 2 inscrições com conflito do INEP sem decisão da banca. Veja quais são na consulta de pendências."),
            new DomainError(CalculoDaClassificacaoErrorCodes.ConflitoDoInepPendente, "Medicina, ENEM 2024: 1 inscrição com conflito do INEP sem decisão da banca. Veja quais são na consulta de pendências."),
            new DomainError(CalculoDaClassificacaoErrorCodes.NotaDaEtapaAusente, "Medicina: 1 inscrição sem nota. Veja quais são na consulta de pendências."));
    }

    [Fact(DisplayName = "Dois cursos com o mesmo nome saem com o nome completo, e cada causa tem o seu código")]
    public void Agrupar_CursosDeMesmoNome_NomeCompleto()
    {
        CausaDaPendenciaDoCalculo[] causas = Enum.GetValues<CausaDaPendenciaDoCalculo>();

        IReadOnlyList<DomainError> recusas = RecusasDasPendenciasDoCalculo.Agrupar([.. causas.Select(static causa => Pendencia(causa, 1, Pedagogia, null))], Vagas);

        recusas.Select(static recusa => recusa.Code).Should().OnlyHaveUniqueItems().And.HaveCount(causas.Length);
        recusas.Should().OnlyContain(static recusa => recusa.Message.StartsWith("Pedagogia (Licenciatura) — Campus Universitário de Marabá — Marabá — Noturno: 1 inscrição ", StringComparison.Ordinal));
    }

    private static PendenciaDoCalculo Pendencia(CausaDaPendenciaDoCalculo causa, int numero, Guid curso, string? edicao) =>
        new(causa, Guid.CreateVersion7(), $"{numero}", curso, 1, edicao is null ? null : EdicaoDoEnemDaNota.De(edicao));

    private static ConfiguracaoDistribuicaoVagas Oferta(Guid id, CopiaDaOfertaDeCurso copia) =>
        ApoioDasModalidadesOfertadas.Oferta(id, [DistribuicaoDeVagasDeTeste.Fixada("AC", 1)], copia, 1);
}
