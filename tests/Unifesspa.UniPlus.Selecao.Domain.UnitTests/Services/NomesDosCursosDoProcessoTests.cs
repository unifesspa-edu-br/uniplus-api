namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.OfertasDeCurso;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class NomesDosCursosDoProcessoTests
{
    [Fact(DisplayName = "O curso sai só com o nome; dois cursos com o mesmo nome saem com unidade, cidade e turno")]
    public void De_CursosDeMesmoNome_NomeCompleto()
    {
        const string nomeCompleto = "Pedagogia (Licenciatura) — Campus Universitário de Marabá — Marabá — Noturno";
        Guid medicina = Guid.CreateVersion7(), pedagogia = Guid.CreateVersion7(), outraPedagogia = Guid.CreateVersion7();
        VagasDeclaradas vagas = new(
            [Oferta(medicina, OfertaCursoDeTeste.Medicina), Oferta(pedagogia, OfertaCursoDeTeste.Pedagogia), Oferta(outraPedagogia, OfertaCursoDeTeste.Pedagogia)],
            new(1, false), false, null, null, null, null);

        IReadOnlyDictionary<Guid, string> nomes = NomesDosCursosDoProcesso.De(vagas);

        nomes.Should().Equal(new Dictionary<Guid, string>
        {
            [medicina] = "Medicina",
            [pedagogia] = nomeCompleto,
            [outraPedagogia] = nomeCompleto,
        });
    }

    private static ConfiguracaoDistribuicaoVagas Oferta(Guid id, CopiaDaOfertaDeCurso copia) =>
        ApoioDasModalidadesOfertadas.Oferta(id, [DistribuicaoDeVagasDeTeste.Fixada("AC", 1)], copia, 1);
}
