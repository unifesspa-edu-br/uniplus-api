namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class LeituraDoPreenchimentoDasVagas
{
    internal static PreenchimentoLido Ler(VagasNoDocumento vagas, DistribuicoesLidas distribuicoes, CadastrosCitadosNoDocumento cadastros)
    {
        if (vagas.Preenchimento is not { } bloco)
        {
            return new(null, []);
        }

        PreenchimentoDeclarado declarado = new(Resolver(bloco.RegraDeOcupacao, cadastros),
            Resolver(bloco.RegraDoQuadroDeRemanejamento, cadastros), Resolver(bloco.RegraDoMomentoDoRemanejamento, cadastros),
            bloco.OrdemDeOcupacao, bloco.QuadroDeRemanejamento);
        return distribuicoes.Recusadas.Count > 0 ? SemOfertas(declarado) : ComOfertas(declarado, distribuicoes);
    }

    private static RegraCitada? Resolver(ReferenciaDeRegraNoDocumento? referencia, CadastrosCitadosNoDocumento cadastros) =>
        referencia is null ? null : new(cadastros.Regra(referencia.Codigo, referencia.Versao));

    private static PreenchimentoLido SemOfertas(PreenchimentoDeclarado declarado) =>
        new(null, RecusasDasVagas.Partes("preenchimentoDasVagas", 0, "preenchimentoDasVagas",
            RegrasDoPreenchimentoDasVagas.ConferirSemAsOfertas(declarado)));

    private static PreenchimentoLido ComOfertas(PreenchimentoDeclarado declarado, DistribuicoesLidas distribuicoes)
    {
        Result<PreenchimentoDasVagas> resultado = RegrasDoPreenchimentoDasVagas.Planejar(
            [.. distribuicoes.Adotadas.Select(static adotada => adotada.Distribuicao!)], declarado);
        return new(resultado.IsSuccess ? resultado.Value : null,
            RecusasDasVagas.Partes("preenchimentoDasVagas", 0, "preenchimentoDasVagas", resultado.Errors));
    }
}
