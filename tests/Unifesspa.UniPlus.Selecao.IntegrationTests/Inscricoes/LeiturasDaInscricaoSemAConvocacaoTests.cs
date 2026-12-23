namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDaInscricaoGravada;

[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class LeiturasDaInscricaoSemAConvocacaoTests(InscricaoDbFixture fixture)
{
    private readonly CenarioDaInscricaoGravada _cenario = new(fixture);

    [Fact(DisplayName = "A correção pendente de uma convocação não entra nas correções da inscrição")]
    public async Task CorrecoesDaInscricao_ComCorrecaoDeConvocacao_NaoATrazem()
    {
        (Guid inscricaoId, Guid preenchimentoId) = await GravarComPreenchimentoDeConvocacaoAsync();
        await using UniPlusDbContext contexto = _cenario.CriarDbContext();
        await GravarCorrecaoAsync(contexto, inscricaoId, preenchimentoId);

        CorrecaoPendenteRepository correcoes = new(contexto, _cenario.Encryption, TimeProvider.System);

        (await correcoes.ObterDaInscricaoAsync(inscricaoId)).Todas.Should().BeEmpty();
    }

    [Fact(DisplayName = "Os documentos de uma convocação saem só na lista das convocações")]
    public async Task Documentos_DeConvocacao_SaemSoNaListaDasConvocacoes()
    {
        (Guid inscricaoId, Guid preenchimentoId) = await GravarComPreenchimentoDeConvocacaoAsync();
        await using UniPlusDbContext contexto = _cenario.CriarDbContext();
        Guid[] gravados = await GravarDocumentosAsync(contexto, inscricaoId, preenchimentoId);
        DocumentoDaInscricaoRepository documentos = new(contexto);

        (await documentos.ListarApresentacoesDaInscricaoAsync(inscricaoId)).Should().BeEmpty();
        (await documentos.ListarDocumentosDaCorrecaoAsync(inscricaoId)).Should().BeEmpty();
        (await documentos.ListarDocumentosDasConvocacoesAsync(inscricaoId)).Select(static d => d.Id).Should().BeEquivalentTo(gravados);
    }

    [Fact(DisplayName = "O identificador respondido só numa convocação não é localizado como resposta da inscrição")]
    public async Task LocalizarIdentificador_SoNaConvocacao_NaoEncontra()
    {
        (Guid inscricaoId, _) = await GravarComPreenchimentoDeConvocacaoAsync();
        await _cenario.ExecutarAsync("""
            INSERT INTO selecao.respostas_da_inscricao (id, inscricao_id, preenchimento_id, codigo_do_dado, origem, tipo, valor_cifrado)
            SELECT gen_random_uuid(), inscricao_id, id, 'IDENTIFICADOR_DA_CONVOCACAO', 'INFORMADA', 'TEXTO', '\x00'::bytea
            FROM selecao.preenchimentos_do_formulario WHERE inscricao_id = @id AND convocacao_id IS NOT NULL
            """, inscricaoId);
        await using UniPlusDbContext contexto = _cenario.CriarDbContext();

        RespostaIdentificadora? resposta = await _cenario.Repositorio(contexto)
            .LocalizarIdentificadorAsync(inscricaoId, "IDENTIFICADOR_DA_CONVOCACAO", grupoCodigo: null, ocorrenciaId: null);

        resposta.Should().BeNull();
    }

    private async Task<(Guid InscricaoId, Guid PreenchimentoId)> GravarComPreenchimentoDeConvocacaoAsync()
    {
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.FernandaDrumond, Guid.CreateVersion7());
        inscricao.Salvar(PreenchimentoComNomeSocial("Ariel"), Admitidas, PrecondicaoDe(inscricao)).IsSuccess.Should().BeTrue();
        await _cenario.GravarAsync(inscricao);
        CenarioDaConvocacaoGravada convocacao = new(_cenario);
        await convocacao.GravarPreenchimentoAsync(inscricao.Id);
        return (inscricao.Id, await convocacao.PreenchimentoAsync(inscricao.Id));
    }

    private static async Task<Guid> GravarCorrecaoAsync(UniPlusDbContext contexto, Guid inscricaoId, Guid preenchimentoId)
    {
        CorrecaoPendenteRecord correcao = new()
        {
            Id = Guid.CreateVersion7(),
            InscricaoId = inscricaoId,
            PreenchimentoId = preenchimentoId,
            ConteudoCifrado = [0],
            CreatedAt = TimeProvider.System.GetUtcNow(),
        };
        contexto.CorrecoesPendentes.Add(correcao);
        await contexto.SaveChangesAsync();
        return correcao.Id;
    }

    private static async Task<Guid[]> GravarDocumentosAsync(UniPlusDbContext contexto, Guid inscricaoId, Guid preenchimentoId)
    {
        Guid correcaoId = await GravarCorrecaoAsync(contexto, inscricaoId, preenchimentoId);
        DocumentoExigido exigencia = new DocumentoExigidoBuilder().Criar().Value!;
        ApresentacaoDeDocumento apresentacao = ApresentacaoDeDocumento.Criar(inscricaoId, preenchimentoId, exigencia, null, null).Value!;
        ApresentacaoDaCorrecaoPendente emCorrecao = ApresentacaoDaCorrecaoPendente.Criar(correcaoId, exigencia, null);
        contexto.ApresentacoesDeDocumento.Add(apresentacao);
        contexto.ApresentacoesDaCorrecaoPendente.Add(emCorrecao);
        await contexto.SaveChangesAsync();
        return [apresentacao.Id, emCorrecao.Id];
    }
}
