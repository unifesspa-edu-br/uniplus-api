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

        PreenchimentoDeclarado declarado = Declarar(bloco, cadastros);
        return distribuicoes.Recusadas.Count > 0 ? SemOfertas(declarado) : ComOfertas(vagas, [.. distribuicoes.Adotadas.Select(static adotada => adotada.Distribuicao!)], cadastros);
    }

    internal static PreenchimentoLido ComOfertas(VagasNoDocumento vagas, IReadOnlyCollection<ConfiguracaoDistribuicaoVagas> ofertas, CadastrosCitadosNoDocumento cadastros) =>
        vagas.Preenchimento is { } bloco ? Planejar(Declarar(bloco, cadastros), ofertas) : new(null, []);

    private static PreenchimentoDeclarado Declarar(PreenchimentoNoDocumento bloco, CadastrosCitadosNoDocumento cadastros) => new(Resolver(bloco.RegraDeOcupacao, cadastros),
            Resolver(bloco.RegraDoQuadroDeRemanejamento, cadastros), Resolver(bloco.RegraDoMomentoDoRemanejamento, cadastros),
            bloco.OrdemDeOcupacao, bloco.QuadroDeRemanejamento);

    private static RegraCitada? Resolver(ReferenciaDeRegraNoDocumento? referencia, CadastrosCitadosNoDocumento cadastros) =>
        referencia is null ? null : new(cadastros.Regra(referencia.Codigo, referencia.Versao));

    private static PreenchimentoLido SemOfertas(PreenchimentoDeclarado declarado) =>
        new(null, RecusasDasVagas.Partes("preenchimentoDasVagas", 0, "preenchimentoDasVagas",
            RegrasDoPreenchimentoDasVagas.ConferirSemAsOfertas(declarado)));

    private static PreenchimentoLido Planejar(PreenchimentoDeclarado declarado, IReadOnlyCollection<ConfiguracaoDistribuicaoVagas> ofertas)
    {
        Result<PreenchimentoDasVagas> resultado = RegrasDoPreenchimentoDasVagas.Planejar(
            ofertas, declarado);
        return new(resultado.IsSuccess ? resultado.Value : null,
            RecusasDasVagas.Partes("preenchimentoDasVagas", 0, "preenchimentoDasVagas", resultado.Errors));
    }
}
