namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Monolito.TestSupport.Migracoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// O comprovante de uma convocação gravado antes de o banco ter as colunas do vínculo. O conteúdo e o hash são os do teste de
/// hash fixo do domínio, calculado antes desta mudança.
/// </summary>
public sealed class GuardaAConsultaDeVinculoDaChamadaTests : IAsyncLifetime, IDisposable
{
    private const string HashAnterior = "907a145b8af8308eb75e1f9647dbeee95ca9fb8364151dbfadc62051600bb089";

    private readonly BancoParadoNaMigrationAnterior _banco = new("GuardaAConsultaDeVinculoDaChamada");

    public Task InitializeAsync() => _banco.InitializeAsync();
    public Task DisposeAsync() => _banco.DisposeAsync();
    public void Dispose() => _banco.Dispose();

    [Fact(DisplayName = "O comprovante anterior continua igual e íntegro, sem resposta sobre o vínculo, e a linha não é regravada")]
    public async Task Migration_ComComprovanteAnterior_NaoRegravaEContinuaIntegro()
    {
        await _banco.ExecutarSqlAsync(InserirComprovante);
        string[] antes = await _banco.LerStringsAsync(LerLinhaNoDisco);
        antes.Should().ContainSingle();

        await _banco.Migrador.MigrateAsync(_banco.Atual);

        (await _banco.LerStringsAsync(LerLinhaNoDisco)).Should().Equal(antes);
        ComprovanteInscricao lido = await _banco.Contexto.Set<ComprovanteInscricao>().AsNoTracking().SingleAsync();
        lido.HashIntegridade.Should().Be(HashAnterior);
        lido.Vinculo.Should().BeNull();
        lido.IntegridadeConfere().Should().BeTrue();
    }

    // O arquivo da tabela, a transação e a posição mudam se a linha for regravada; as colunas novas ficam fora do conteúdo.
    private const string LerLinhaNoDisco = """
        SELECT concat_ws('|', pg_relation_filenode('selecao.comprovantes_inscricao'), c.xmin, c.ctid,
            to_jsonb(c) - 'possui_vinculo' - 'vinculo_consultado_em')
        FROM selecao.comprovantes_inscricao c
        """;

    private const string InserirComprovante = $$"""
        SET session_replication_role = replica;
        INSERT INTO selecao.comprovantes_inscricao
            (id, inscricao_id, numero_inscricao, instante, hash_integridade, respostas, derivados, grupos, aceites, documentos,
             convocacao_id, formulario_codigo, versao_configuracao_id, modalidade_codigo, modalidade_nome)
        VALUES (gen_random_uuid(), '01a12693-0000-7000-8000-0000000000e1', '00000001', '2026-02-03T12:00:00Z', '{{HashAnterior}}',
            '{"PROFISSAO": "Pescadora"}', '{}', '{}',
            jsonb_build_array(jsonb_build_object('FormularioCodigo', 'HABILITACAO', 'Codigo', 'VERACIDADE',
                'VersaoId', '01a12693-0000-7000-8000-000000000001', 'HashVersao', repeat('a', 64))),
            '[]', '01a12693-0000-7000-8000-0000000000c1', 'HABILITACAO', '01a12693-0000-7000-8000-0000000000f1',
            'LB_EP', 'Baixa renda e escola pública');
        SET session_replication_role = DEFAULT;
        """;
}
