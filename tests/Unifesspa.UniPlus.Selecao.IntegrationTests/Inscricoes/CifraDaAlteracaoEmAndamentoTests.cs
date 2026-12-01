namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class CifraDaAlteracaoEmAndamentoTests(InscricaoDbFixture fixture)
{
    private readonly CenarioDosArquivosDaInscricao _arquivos = new(fixture);
    private readonly CenarioDaInscricaoGravada _inscricao = new(fixture);

    [Fact(DisplayName = "O conteúdo cifrado da alteração em andamento é guardado e lido sem perda")]
    public async Task ConteudoCifradoDaAlteracao_GuardadoELido_SemPerda()
    {
        const string conteudo = "Conteúdo de exemplo da alteração";
        await _arquivos.GravarAsync();
        await GravarConteudoAsync(conteudo);
        List<byte[]> linhas = await _inscricao.ConsultarAsync("SELECT conteudo_cifrado FROM selecao.alteracoes_em_andamento WHERE inscricao_id = @id", _arquivos.InscricaoId, static l => (byte[])l[0]);
        byte[] cifrado = linhas.Should().ContainSingle().Subject;
        cifrado.AsSpan().IndexOf(Encoding.UTF8.GetBytes(conteudo)).Should().Be(-1);
        Encoding.UTF8.GetString(await _inscricao.Encryption.DecryptAsync(SelecaoEncryptionKeys.SensiveisAesGcm, cifrado)).Should().Be(conteudo);
    }

    private async Task GravarConteudoAsync(string conteudo)
    {
        await using UniPlusDbContext db = _inscricao.CriarDbContext();
        AlteracaoEmAndamentoRecord alteracao = await db.AlteracoesEmAndamento.SingleAsync(a => a.InscricaoId == _arquivos.InscricaoId);
        alteracao.ConteudoCifrado = await _inscricao.Encryption.EncryptAsync(SelecaoEncryptionKeys.SensiveisAesGcm, Encoding.UTF8.GetBytes(conteudo), CancellationToken.None);
        await db.SaveChangesAsync();
    }
}
