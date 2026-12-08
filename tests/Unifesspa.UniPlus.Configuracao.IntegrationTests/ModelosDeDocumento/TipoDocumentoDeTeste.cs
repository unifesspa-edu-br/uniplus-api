namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.ModelosDeDocumento;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;

internal static class TipoDocumentoDeTeste
{
    public static TipoDocumento Criar(UniPlusDbContext db)
    {
        string codigo = $"DOC_{Guid.NewGuid().ToString("N")[..12].ToUpperInvariant()}";
        TipoDocumento tipo = TipoDocumento.Criar(new DeclaracaoDoTipoDocumento(codigo, "Tipo para modelo público", null, "OUTROS", ["PDF", "DOCX"], 10 * 1024 * 1024,
            ClassificacaoProtecao: ClassificacaoDeProtecao.Pessoal, FinalidadeTratamento: "Comprovação documental do candidato.",
            HipoteseLegal: HipoteseLegalTratamento.CumprimentoObrigacaoLegal)).Value!;
        db.TiposDocumento.Add(tipo);
        return tipo;
    }
}
