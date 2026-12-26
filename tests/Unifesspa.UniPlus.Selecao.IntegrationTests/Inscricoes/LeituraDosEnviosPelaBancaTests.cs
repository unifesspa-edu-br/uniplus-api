namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDaInscricaoGravada;

/// <summary>O que a banca lê dos envios de uma inscrição, no banco: formulários, comprovantes e respostas.</summary>
[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class LeituraDosEnviosPelaBancaTests(InscricaoDbFixture fixture)
{
    private const string DadoDaConvocacao = "DADO_DA_CONVOCACAO";
    private const string DadoDaInscricao = "NOME_SOCIAL";

    private readonly CenarioDaInscricaoGravada _cenario = new(fixture);

    [Fact(DisplayName = "Lista o formulário enviado na convocação e os comprovantes, e deixa de fora o que voltou a rascunho")]
    public async Task Listar_SoOQueFoiEnviado()
    {
        (Guid inscricaoId, Guid preenchimentoId) = await GravarAsync("000943", Guid.CreateVersion7());

        EnviosDasInscricoes enviados = await ListarAsync(inscricaoId);
        await _cenario.ExecutarAsync("""
            UPDATE selecao.preenchimentos_do_formulario SET situacao = 'RASCUNHO', enviado_em = NULL, enviado_por = NULL
            WHERE inscricao_id = @id AND convocacao_id IS NOT NULL
            """, inscricaoId);
        EnviosDasInscricoes comRascunho = await ListarAsync(inscricaoId);

        enviados.Formularios.Should().ContainSingle(formulario => formulario.PreenchimentoId == preenchimentoId && formulario.ConvocacaoId != null);
        enviados.Comprovantes.Should().ContainSingle(static comprovante => comprovante.ConvocacaoId == null);
        comRascunho.Formularios.Should().NotContain(formulario => formulario.PreenchimentoId == preenchimentoId);
    }

    [Fact(DisplayName = "Cada pedido traz só as respostas dos envios dele, ainda que sejam da mesma inscrição")]
    public async Task LerDosEnvios_MesmaInscricao_SeparaPeloEnvio()
    {
        (Guid inscricaoId, Guid daConvocacao) = await GravarAsync("000942", Guid.CreateVersion7());
        Guid daInscricao = (await _cenario.ConsultarAsync(
            "SELECT id FROM selecao.preenchimentos_do_formulario WHERE inscricao_id = @id AND convocacao_id IS NULL", inscricaoId, static r => r.GetGuid(0))).Single();
        RespostasDeEnvios soInscricao = new(Guid.CreateVersion7(), inscricaoId, new HashSet<Guid> { daInscricao });
        RespostasDeEnvios comConvocacao = new(Guid.CreateVersion7(), inscricaoId, new HashSet<Guid> { daInscricao, daConvocacao });
        await using UniPlusDbContext contexto = _cenario.CriarDbContext();

        IReadOnlyDictionary<Guid, RespostasLidas> lidas = await new LeitorDasRespostasDasInscricoes(contexto, new ValorGravadoDaResposta(_cenario.Encryption, new RespostasCifradasLidas()))
            .LerDosEnviosAsync([soInscricao, comConvocacao], new(new HashSet<string>(StringComparer.Ordinal) { DadoDaInscricao, DadoDaConvocacao },
                new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal)), CancellationToken.None);

        lidas[soInscricao.Chave].Formulario.Preenchimento.Respostas.Keys.Should().BeEquivalentTo([DadoDaInscricao]);
        lidas[comConvocacao.Chave].Formulario.Preenchimento.Respostas.Keys.Should().BeEquivalentTo([DadoDaInscricao, DadoDaConvocacao]);
    }

    [Fact(DisplayName = "O formulário e o documento que pertencem a um recurso não são lidos")]
    public async Task Listar_DeRecurso_FicaDeFora()
    {
        Guid processoId = await _cenario.PublicarProcessoAsync();
        (Guid inscricaoId, Guid preenchimentoId) = await GravarAsync("000941", processoId);
        Guid daConvocacao = await GravarDocumentoAsync(inscricaoId, preenchimentoId);
        Guid doRecurso = await GravarDocumentoAsync(inscricaoId, preenchimentoId);
        await _cenario.ExecutarAsync("UPDATE selecao.apresentacoes_de_documento SET recurso_id = gen_random_uuid() WHERE id = @id", doRecurso);

        DocumentosDosEnvios documentos = await ListarDocumentosAsync(inscricaoId, preenchimentoId);
        await LigarFormularioDaConvocacaoARecursoAsync(processoId, inscricaoId);
        EnviosDasInscricoes enviados = await ListarAsync(inscricaoId);

        documentos.Apresentacoes.Should().ContainSingle().Which.Id.Should().Be(daConvocacao);
        documentos.Comprovados.Should().ContainSingle().Which.InscricaoId.Should().Be(inscricaoId);
        enviados.Formularios.Should().NotContain(formulario => formulario.PreenchimentoId == preenchimentoId);
    }

    private async Task LigarFormularioDaConvocacaoARecursoAsync(Guid processoId, Guid inscricaoId)
    {
        Guid prazo = await _cenario.AcrescentarPrazoDeRecursoAsync(processoId);
        await _cenario.ExecutarAsync($"""
            UPDATE selecao.preenchimentos_do_formulario SET recurso_id = gen_random_uuid(), prazo_de_recurso_id = '{prazo}'
            WHERE inscricao_id = @id AND convocacao_id IS NOT NULL
            """, inscricaoId);
    }

    private async Task<Guid> GravarDocumentoAsync(Guid inscricaoId, Guid preenchimentoId)
    {
        await using UniPlusDbContext contexto = _cenario.CriarDbContext();
        ApresentacaoDeDocumento documento = ApresentacaoDeDocumento
            .Criar(inscricaoId, preenchimentoId, new DocumentoExigidoBuilder().Criar().Value!, null, null).Value!;
        contexto.ApresentacoesDeDocumento.Add(documento);
        await contexto.SaveChangesAsync();
        return documento.Id;
    }

    private async Task<DocumentosDosEnvios> ListarDocumentosAsync(Guid inscricaoId, Guid preenchimentoId)
    {
        Guid comprovanteId = (await ListarAsync(inscricaoId)).Comprovantes.Single(static comprovante => comprovante.ConvocacaoId == null).Id;
        await using UniPlusDbContext contexto = _cenario.CriarDbContext();
        return await new LeitorDosEnviosDasInscricoes(contexto).ListarDocumentosAsync([preenchimentoId], [comprovanteId], CancellationToken.None);
    }

    private async Task<EnviosDasInscricoes> ListarAsync(Guid inscricaoId)
    {
        await using UniPlusDbContext contexto = _cenario.CriarDbContext();
        return await new LeitorDosEnviosDasInscricoes(contexto).ListarAsync([inscricaoId], CancellationToken.None);
    }

    private async Task<(Guid InscricaoId, Guid PreenchimentoId)> GravarAsync(string comprovante, Guid processoId)
    {
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.FernandaDrumond, processoId);
        inscricao.Salvar(PreenchimentoComNomeSocial("Ariel"), Admitidas, PrecondicaoDe(inscricao)).IsSuccess.Should().BeTrue();
        await _cenario.GravarAsync(inscricao, Enviar(inscricao, comprovante).Value!);
        CenarioDaConvocacaoGravada convocacao = new(_cenario);
        await convocacao.GravarPreenchimentoAsync(inscricao.Id);
        return (inscricao.Id, await convocacao.PreenchimentoAsync(inscricao.Id));
    }
}
