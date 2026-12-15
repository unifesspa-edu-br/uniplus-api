namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

internal static class RecursoDeAtendimentoDeTeste
{
    internal static AtendimentoEspecializado Criar() =>
        AtendimentoEspecializado.Criar([], [RecursoOfertado.Criar(new Guid("019fee1e-7000-7000-8000-000000000002"), "LEDOR", "Ledor")], []).Value!;

    internal static AtendimentoEspecializado Criar(UniPlusDbContext db)
    {
        string codigo = $"LEDOR_{Guid.NewGuid():N}".ToUpperInvariant();
        string nome = $"Ledor {codigo}";
        RecursoAcessibilidade recurso = RecursoAcessibilidade.Criar(codigo, nome, null).Value!;
        db.Add(recurso);
        return AtendimentoEspecializado.Criar([], [RecursoOfertado.Criar(recurso.Id, codigo, nome)], []).Value!;
    }
}
