namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;

using System.Text.Json;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Ofertas de curso com a ampla concorrência, a cota da lei para escola pública e duas ações afirmativas. Cada chamada cria
/// modalidades novas, para que duas ofertas só sejam iguais pelo conteúdo.
/// </summary>
internal static class OfertasComCotaDeTeste
{
    internal const string Ampla = "AC";
    internal const string CotaDaLei = "LI_EP";
    internal const string ReservaPcd = "AC_PCD";
    internal const string ReservaIndigena = "AC_I";
    internal const string ConcorrerPcd = "CONCORRER_PCD";

    internal static ConfiguracaoDistribuicaoVagas Oferta(Guid curso, int vagasPorModalidade, params string[] modalidades) =>
        ConfiguracaoDistribuicaoVagas.Criar(curso, new DistribuicaoDeVagasDeclarada
        {
            VagasOfertadasBase = vagasPorModalidade * modalidades.Length,
            PercentualDaReservaLegal = 1m,
            RegraDeDistribuicao = ReferenciaRegra.De(RegraDeDistribuicaoDeVagas.Institucional.Codigo(), "v1", new string('a', 64)),
            Modalidades = [.. modalidades.Select(codigo => ModalidadeSelecionada.Criar(NoCadastro(codigo), vagasPorModalidade).Value!)],
        }, new DadosDaOfertaNoCadastro { OfertaCurso = OfertaCursoDeTeste.Medicina }).Value!;

    private static ModalidadeNoCadastro NoCadastro(string codigo) => codigo switch
    {
        Ampla => Da(codigo, NaturezaLegalModalidade.Ampla),
        CotaDaLei => Da(codigo, NaturezaLegalModalidade.CotaReservada),
        ReservaIndigena => Da(codigo, NaturezaLegalModalidade.AcaoAfirmativa),
        ReservaPcd => Da(codigo, NaturezaLegalModalidade.AcaoAfirmativa) with
        {
            RegraDeAplicabilidade = PredicadoDnf.CriarDeCondicoesAgrupadas(
                [(0, CondicaoDnf.Criar(ConcorrerPcd, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!)]).Value!,
        },
        _ => throw new ArgumentOutOfRangeException(nameof(codigo), codigo, "Modalidade sem cadastro neste teste."),
    };

    private static ModalidadeNoCadastro Da(string codigo, NaturezaLegalModalidade natureza) =>
        ModalidadesNoCadastroDeTeste.Da(codigo, natureza, ComposicaoVagasModalidade.SuplementarAoTotal);
}
