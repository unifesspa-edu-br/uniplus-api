namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.EtapasLidasDeTeste;

/// <summary>
/// A publicação de referência do recurso da fase é conferida na leitura mesmo quando a regra de recurso é recusada, para que a
/// falha não fique escondida atrás da recusa da regra. Com publicação da fase recusada, a referência não é julgada.
/// </summary>
public sealed class PublicacaoDeReferenciaDaFaseNaLeituraTests
{
    private const string RegraCodigo = "/cronograma/fases/0/regraRecurso/regraCodigo";
    private const string PublicacaoDeReferencia = "/cronograma/fases/0/regraRecurso/publicacaoDeReferenciaAtoCodigo";
    private const string ForaDosPreliminares = "RegraRecursoFase.AncoraNaoEhProdutoPreliminarDaFase";
    private const string AtoForaDosPreliminares = "ATO-FORA";

    private static readonly ReferenciaDeRegraNoDocumento RegraDigitada = new("REGRA-DIGITADA", "v1");
    private static readonly ReferenciaDeRegraNoDocumento RegraValida = new(RegraDePrazoDoRecurso.ContadoDaPublicacaoDoAto.Codigo(), "v1");

    [Fact(DisplayName = "Com a regra de recurso recusada, a publicação de referência fora dos preliminares também é recusada, e o item não fica aprovado")]
    public void RegraRecusada_ReferenciaForaDosPreliminares_Recusada()
    {
        IdentificacaoECronogramaLidos lidos = Ler(Documento(FaseComRegra(RegraDigitada, AtoForaDosPreliminares, 2m, Preliminar(0, AtoDoResultado))));

        PartesRecusadas(lidos).Should().Equal((RegraCodigo, FaseCronogramaErrorCodes.RegraDeRecursoInvalida), (PublicacaoDeReferencia, ForaDosPreliminares));
        ItemAprovado(lidos).Should().BeFalse();
    }

    [Fact(DisplayName = "Com a regra de recurso recusada e a fase sem resultado preliminar, a falta do preliminar também é recusada")]
    public void RegraRecusada_FaseSemPreliminar_Recusada() =>
        PartesRecusadas(Ler(Documento(FaseComRegra(RegraDigitada, AtoDoResultado, 2m, Definitivo(0, AtoDoResultado))))).Should().Equal(
            (RegraCodigo, FaseCronogramaErrorCodes.RegraDeRecursoInvalida),
            ("/cronograma/fases/0/publicacoesPrevistas", "RegraRecursoFase.FaseSemProdutoPreliminar"));

    [Fact(DisplayName = "Com a regra de recurso não adotada pelo prazo, a publicação de referência fora dos preliminares sai antes do prazo")]
    public void RegraNaoAdotadaPeloPrazo_ReferenciaRecusadaAntesDoPrazo() =>
        PartesRecusadas(Ler(Documento(FaseComRegra(RegraValida, AtoForaDosPreliminares, 0m, Preliminar(0, AtoDoResultado))))).Should().Equal(
            (PublicacaoDeReferencia, ForaDosPreliminares), ("/cronograma/fases/0/regraRecurso/prazoValor", "RegraRecursoFase.PrazoNaoPositivo"));

    [Fact(DisplayName = "Com publicação da fase recusada, a publicação de referência não é julgada, e o item não fica aprovado")]
    public void PublicacaoRecusada_ReferenciaSemJulgar()
    {
        IdentificacaoECronogramaLidos lidos = Ler(Documento(
            FaseComRegra(RegraDigitada, AtoForaDosPreliminares, 2m, Preliminar(0, AtoDoResultado), Preliminar(1, "ATO-DIGITADO"))));

        PartesRecusadas(lidos).Should().Equal(
            ("/cronograma/fases/0/publicacoesPrevistas/1/atoCodigo", FaseCronogramaErrorCodes.AtoDoProdutoNaoEncontrado),
            (RegraCodigo, FaseCronogramaErrorCodes.RegraDeRecursoInvalida));
        ItemAprovado(lidos).Should().BeFalse();
    }

    [Fact(DisplayName = "Controle: com a regra e o prazo válidos, a publicação de referência fora dos preliminares é a única recusa")]
    public void RegraValida_ReferenciaForaDosPreliminares_UnicaRecusa() =>
        Codigos(Ler(Documento(FaseComRegra(RegraValida, AtoForaDosPreliminares, 2m, Preliminar(0, AtoDoResultado))))).Should().Equal(ForaDosPreliminares);

    private static FaseNoDocumento FaseComRegra(
        ReferenciaDeRegraNoDocumento regra, string publicacaoDeReferencia, decimal prazo, params ProdutoNoDocumento[] produtos)
    {
        FaseNoDocumento fase = Fase(0, "resultado", "RESULTADO").Publicando(produtos);
        return fase with
        {
            Publicacoes = fase.Publicacoes with { TiposDeDecisao = ["CLASSIFICACAO"] },
            RegraDeRecurso = new(regra, publicacaoDeReferencia, ParametrosDoRecursoDeTeste.Declarados(prazo, UnidadePrazo.DiasUteis),
                [Procedimento(0, TipoMotivoDeDecisao.Classificacao)]),
        };
    }

    // Os códigos de toda recusa da fase: na leitura e na conferência da configuração.
    private static string[] Codigos(IdentificacaoECronogramaLidos lidos) =>
        [.. PartesRecusadas(lidos).Select(static parte => parte.Codigo), .. Cronograma(lidos).RecusasDasDeclaracoes().Select(static recusa => recusa.Error.Code)];

    private static bool ItemAprovado(IdentificacaoECronogramaLidos lidos) => Cronograma(lidos).ItemDaAncoraDoRecurso().Ok;
}
