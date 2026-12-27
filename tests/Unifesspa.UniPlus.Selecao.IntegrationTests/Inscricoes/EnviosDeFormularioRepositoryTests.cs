namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;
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
    }

    [Fact]
    public async Task PorInscricao_MotivosRecursoEFormularioRetirado_RetornaSomenteEnviosDeFormularioSemRecurso()
    {
        Inscricao inscricao = await InscricaoComDocumentoSemFormularioRetiradoAsync();
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        Guid versaoDoEnvioRetirado = await CriarOutraVersaoAsync(db, inscricao);
        db.PreenchimentosDoFormulario.AddRange(LinhasHistoricas(inscricao, versaoDoEnvioRetirado));
        db.PreenchimentosDoFormulario.Add(EnviadoNoRecurso(inscricao, await PrazoDeRecursoNoBanco.AcrescentarAsync(db, inscricao.ProcessoSeletivoId)));
        await db.SaveChangesAsync();
        EnviosDeFormulario repositorio = new(db);
        IReadOnlyList<EnvioDeFormulario> envios = await repositorio.PorInscricaoAsync(inscricao.ProcessoSeletivoId, inscricao.Id);
        (Inscricao Inscricao, IReadOnlyList<EnvioDeFormulario> FormulariosEnviados)? leitura = await _cenario.Repositorio(db).ObterComEnviosAsync(inscricao.Id, [], CancellationToken.None);
        (Inscricao lida, IReadOnlyList<EnvioDeFormulario> enviadosDaLeitura) = leitura
            ?? throw new InvalidOperationException("A leitura da inscrição com envios devolveu nulo.");
        lida.Id.Should().Be(inscricao.Id);
        enviadosDaLeitura.Should().Equal(envios);
        ConferirSoOFormularioRetirado(enviadosDaLeitura, inscricao, versaoDoEnvioRetirado);
    }

    private static void ConferirSoOFormularioRetirado(
        IReadOnlyList<EnvioDeFormulario> enviados, Inscricao inscricao, Guid versaoDoEnvioRetirado)
    {
        enviados.Should().ContainSingle().Which.Should().Be(
            new EnvioDeFormulario("RETIRADO", "inscricao", versaoDoEnvioRetirado, DateTimeOffset.UnixEpoch));
        versaoDoEnvioRetirado.Should().NotBe(inscricao.Formulario.VersaoFormularioId);
    }

    private static async Task<Guid> CriarOutraVersaoAsync(UniPlusDbContext db, Inscricao inscricao)
    {
        Guid nova = Guid.CreateVersion7();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO selecao.versoes_configuracao (id, processo_seletivo_id, numero_versao, vigente_a_partir_de, versao_do_formato,
                algoritmo_hash, bytes_da_configuracao, conteudo_da_configuracao, hash_configuracao, ato_criador_id, ato_criador_hash,
                ato_criador_retifica_id, ator_usuario_conta_id)
            SELECT {nova}, processo_seletivo_id, numero_versao + 1, vigente_a_partir_de, versao_do_formato, algoritmo_hash,
                bytes_da_configuracao, conteudo_da_configuracao, md5({nova}::text) || md5({nova}::text || 'a'), {nova},
                md5({nova}::text || 'b') || md5({nova}::text || 'c'), ato_criador_id, ator_usuario_conta_id
            FROM selecao.versoes_configuracao WHERE id = {inscricao.Formulario.VersaoFormularioId}
            """);
        return nova;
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

    private static PreenchimentoDoFormularioRecord[] LinhasHistoricas(Inscricao inscricao, Guid versaoDoEnvioRetirado) =>
    [
        Enviado(inscricao, "RETIRADO", MotivoDoPreenchimento.Formulario, versaoDoEnvioRetirado),
        Enviado(inscricao, "IMPORTADO", MotivoDoPreenchimento.Importacao),
        Enviado(inscricao, "CORRIGIDO", MotivoDoPreenchimento.CorrecaoPedida),
        Rascunho(inscricao),
    ];

    private static PreenchimentoDoFormularioRecord EnviadoNoRecurso(Inscricao inscricao, Guid prazoId)
    {
        PreenchimentoDoFormularioRecord doRecurso = Enviado(inscricao, "RECURSO", MotivoDoPreenchimento.Formulario);
        doRecurso.RecursoId = Guid.CreateVersion7();
        doRecurso.PrazoDeRecursoId = prazoId;
        return doRecurso;
    }

    private static PreenchimentoDoFormularioRecord Enviado(Inscricao inscricao, string codigo, MotivoDoPreenchimento motivo, Guid? versao = null) => new()
    {
        Id = Guid.CreateVersion7(),
        InscricaoId = inscricao.Id,
        FormularioCodigo = codigo,
        FaseChave = "inscricao",
        VersaoConfiguracaoId = versao ?? inscricao.Formulario.VersaoFormularioId,
        Motivo = motivo,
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
