namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.Rascunhos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.DocumentosAPublicar;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

/// <summary>
/// Documentos não citados por atos podem ser removidos, mesmo quando confirmados; desconfirmá-los continua proibido.
/// </summary>
public sealed class RetencaoDoDocumentoDoRascunhoTests : IClassFixture<ProcessoSeletivoDbFixture>
{
    private const string RestricaoDeRetencao = "ck_documentos_a_publicar_confirmado_retido";
    private const string ApagarDocumento = "DELETE FROM selecao.documentos_a_publicar WHERE id = @id";
    private const string DesconfirmarDocumento = "UPDATE selecao.documentos_a_publicar SET situacao = @situacao WHERE id = @id";

    private readonly ProcessoSeletivoDbFixture _fixture;

    public RetencaoDoDocumentoDoRascunhoTests(ProcessoSeletivoDbFixture fixture)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        _fixture = fixture;
    }

    [Fact(DisplayName = "Excluir o rascunho apaga o documento confirmado dele e emite a remoção dos objetos")]
    public async Task ExcluirRascunho_ApagaOConfirmadoEEmiteARemocaoDosObjetos()
    {
        Guid rascunhoId = await RascunhosSemeadosParaTeste.SemearRascunhoAsync(_fixture, Guid.CreateVersion7());
        DocumentoAPublicar confirmado = await SemearConfirmadoAsync(rascunhoId);
        await using UniPlusDbContext excluidor = _fixture.CreateDbContext();

        (Result resposta, IEnumerable<object> mensagens) = await new ExclusaoDoRascunhoDeTeste(excluidor).ExcluirNaTransacaoAsync(rascunhoId);

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        mensagens.Should().ContainSingle().Which.Should().BeOfType<RemoverArquivosDosDocumentosRemovidos>()
            .Which.Chaves.Should().BeEquivalentTo([confirmado.ObjectKeyConfirmado!]);
        (await DocumentosDoDonoAsync(rascunhoId)).Should().BeEmpty();
    }

    [Fact]
    public async Task ExcluirRascunho_EmVerificacao_EmiteChaveDefinitivaPrevista()
    {
        Guid rascunhoId = await RascunhosSemeadosParaTeste.SemearRascunhoAsync(_fixture, Guid.CreateVersion7());
        DocumentoAPublicar documento = EnviosPendentesDeTeste.Documento(rascunhoId, relogio: new Unifesspa.UniPlus.Testes.Compartilhado.RelogioFixo(DateTimeOffset.UnixEpoch));
        documento.EnviarParaVerificacao("etag-de-teste").IsSuccess.Should().BeTrue();
        await using UniPlusDbContext contexto = _fixture.CreateDbContext();
        contexto.DocumentosAPublicar.Add(documento);
        await contexto.SaveChangesAsync();
        (Result resposta, IEnumerable<object> mensagens) = await new ExclusaoDoRascunhoDeTeste(contexto).ExcluirNaTransacaoAsync(rascunhoId);
        resposta.IsSuccess.Should().BeTrue();
        mensagens.Should().ContainSingle().Which.Should().BeOfType<RemoverArquivosDosDocumentosRemovidos>()
            .Which.Chaves.Should().Equal(documento.ChaveDefinitivaPrevista);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task DeleteCru_ConfirmadoNaoPublicado_Aceito(int situacaoDoDono)
    {
        Guid dono = situacaoDoDono switch
        {
            0 => Guid.CreateVersion7(),
            1 => (await RascunhosSemeadosParaTeste.SemearProcessoAsync(_fixture, Guid.CreateVersion7())).Id,
            _ => (await RascunhosSemeadosParaTeste.SemearProcessoExcluidoAsync(_fixture, Guid.CreateVersion7())).Id,
        };
        DocumentoAPublicar documento = await SemearConfirmadoAsync(dono);
        await ExecutarAsync(ApagarDocumento, documento.Id);
        (await DocumentosDoDonoAsync(dono)).Should().BeEmpty();
    }

    [Fact(DisplayName = "Desconfirmar o documento de um rascunho continua recusado")]
    public async Task UpdateCru_DesconfirmarDocumentoDeRascunho_Recusado()
    {
        Guid rascunhoId = await RascunhosSemeadosParaTeste.SemearRascunhoAsync(_fixture, Guid.CreateVersion7());
        DocumentoAPublicar documento = await SemearConfirmadoAsync(rascunhoId);

        Func<Task> desconfirmar = () => ExecutarAsync(DesconfirmarDocumento, documento.Id);

        (await desconfirmar.Should().ThrowAsync<PostgresException>()).Which.ConstraintName.Should().Be(RestricaoDeRetencao);
    }

    private async Task<DocumentoAPublicar> SemearConfirmadoAsync(Guid donoId)
    {
        DocumentoAPublicar documento = EnviosPendentesDeTeste.Documento(donoId);
        new Unifesspa.UniPlus.Testes.Compartilhado.DocumentoAPublicarConfirmadoDeTeste(documento).Confirmar(1024, new string('a', 64), TimeProvider.System).IsSuccess.Should().BeTrue();
        await using UniPlusDbContext contexto = _fixture.CreateDbContext();
        contexto.DocumentosAPublicar.Add(documento);
        await contexto.SaveChangesAsync();
        return documento;
    }

    private async Task<IReadOnlyList<DocumentoAPublicar>> DocumentosDoDonoAsync(Guid donoId)
    {
        await using UniPlusDbContext leitura = _fixture.CreateDbContext();
        return await leitura.DocumentosAPublicar.AsNoTracking().Where(d => d.ProcessoSeletivoId == donoId).ToListAsync();
    }

    private async Task ExecutarAsync(string sql, Guid documentoId)
    {
        await using NpgsqlConnection conexao = new(_fixture.ConnectionString);
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new(sql, conexao);
        comando.Parameters.AddWithValue("id", documentoId);
        comando.Parameters.AddWithValue("situacao", StatusArquivoEnviado.Pendente.Codigo());
        await comando.ExecuteNonQueryAsync();
    }
}
