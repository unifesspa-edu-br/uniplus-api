namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static CenarioDaInscricaoGravada;
using static ProcessosDeInscricaoDeTeste;

[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class EnviosDeFormularioRepositoryTests(InscricaoDbFixture fixture)
{
    private readonly CenarioDaInscricaoGravada _cenario = new(fixture);

    [Fact]
    public async Task PorInscricao_EnviadoERascunho_FiltraEIsolaProcessoEInscricao()
    {
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.FernandaDrumond, Guid.CreateVersion7());
        await _cenario.GravarAsync(inscricao);
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        PreenchimentoDoFormularioRecord enviado = await db.PreenchimentosDoFormulario.FirstAsync(p => p.InscricaoId == inscricao.Id);
        enviado.Situacao = SituacaoDoPreenchimento.Enviado;
        enviado.EnviadoEm = DateTimeOffset.UnixEpoch;
        db.PreenchimentosDoFormulario.Add(Rascunho(inscricao));
        await db.SaveChangesAsync();
        EnviosDeFormulario repositorio = new(db);
        (await repositorio.PorInscricaoAsync(inscricao.ProcessoSeletivoId, inscricao.Id)).Should().ContainSingle(e => e.FormularioCodigo == enviado.FormularioCodigo);
        (await repositorio.PorInscricaoAsync(Guid.NewGuid(), inscricao.Id)).Should().BeEmpty();
        (await repositorio.PorInscricaoAsync(inscricao.ProcessoSeletivoId, Guid.NewGuid())).Should().BeEmpty();
        (await repositorio.ExisteNoProcessoAsync(inscricao.ProcessoSeletivoId, enviado.FormularioCodigo!)).Should().BeTrue();
        (await repositorio.ExisteNoProcessoAsync(inscricao.ProcessoSeletivoId, "OUTRO")).Should().BeFalse();
    }

    [Fact]
    public async Task PorInscricao_MotivosRecursoEFormularioRetirado_RetornaSomenteEnviosDeFormularioSemRecurso()
    {
        Inscricao inscricao = await InscricaoComDocumentoSemFormularioRetiradoAsync();
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        db.PreenchimentosDoFormulario.AddRange(LinhasHistoricas(inscricao));
        await db.SaveChangesAsync();
        EnviosDeFormulario repositorio = new(db);
        (await repositorio.PorInscricaoAsync(inscricao.ProcessoSeletivoId, inscricao.Id))
            .Select(e => e.FormularioCodigo).Should().Equal("RETIRADO");
    }

    private async Task<Inscricao> InscricaoComDocumentoSemFormularioRetiradoAsync()
    {
        CenarioDeInscricaoPublicada publicado = new(fixture);
        await using UniPlusDbContext db = publicado.CriarDbContext();
        ProcessoSeletivo processo = NovoProcessoDeInscricao(nameof(PorInscricao_MotivosRecursoEFormularioRetirado_RetornaSomenteEnviosDeFormularioSemRecurso));
        processo.Formularios.Should().NotContain(f => f.Codigo.Valor == "RETIRADO");
        (_, InscricaoDto dto) = await publicado.PublicarEIniciarAsync(db, processo, PersonasDeTeste.FernandaDrumond);
        return await _cenario.LerAsync(dto.Id);
    }

    private static PreenchimentoDoFormularioRecord[] LinhasHistoricas(Inscricao inscricao) =>
    [
        Enviado(inscricao, "RETIRADO", MotivoDoPreenchimento.Formulario),
        Enviado(inscricao, "IMPORTADO", MotivoDoPreenchimento.Importacao),
        Enviado(inscricao, "CORRIGIDO", MotivoDoPreenchimento.CorrecaoPedida),
        Enviado(inscricao, "RECURSO", MotivoDoPreenchimento.Formulario, Guid.CreateVersion7()),
        Rascunho(inscricao),
    ];

    private static PreenchimentoDoFormularioRecord Enviado(Inscricao inscricao, string codigo, MotivoDoPreenchimento motivo, Guid? recursoId = null) => new()
    {
        Id = Guid.CreateVersion7(),
        InscricaoId = inscricao.Id,
        FormularioCodigo = codigo,
        FaseChave = "inscricao",
        VersaoConfiguracaoId = inscricao.Formulario.VersaoFormularioId,
        Motivo = motivo,
        RecursoId = recursoId,
        Situacao = SituacaoDoPreenchimento.Enviado,
        EnviadoEm = DateTimeOffset.UnixEpoch,
        CreatedAt = DateTimeOffset.UnixEpoch,
    };

    private static PreenchimentoDoFormularioRecord Rascunho(Inscricao inscricao) => new()
    {
        Id = Guid.CreateVersion7(),
        InscricaoId = inscricao.Id,
        FormularioCodigo = "OUTRO",
        FaseChave = "inscricao",
        VersaoConfiguracaoId = inscricao.Formulario.VersaoFormularioId,
        Motivo = MotivoDoPreenchimento.Formulario,
        Situacao = SituacaoDoPreenchimento.Rascunho,
        CreatedAt = DateTimeOffset.UnixEpoch,
    };
}
