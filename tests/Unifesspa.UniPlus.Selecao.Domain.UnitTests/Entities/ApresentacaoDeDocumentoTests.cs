namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;

public sealed class ApresentacaoDeDocumentoTests
{
    private readonly DocumentoExigido _exigencia = new DocumentoExigidoBuilder().Construir();

    [Theory]
    [InlineData(null, null)]
    [InlineData("FAMILIA", "pessoa-1")]
    public void Criar_GrupoEPessoaJuntosOuAusentes_Aceita(string? grupo, string? membro)
    {
        Guid preenchimento = Guid.NewGuid();
        ApresentacaoDeDocumento documento = ApresentacaoDeDocumento.Criar(Guid.NewGuid(), preenchimento, _exigencia, grupo, membro).Value!;
        (documento.GrupoCodigo, documento.MembroId, documento.PreenchimentoId).Should().Be((grupo, membro, preenchimento));
    }

    [Fact]
    public void Criar_ExigenciaInformada_CopiaTipoDoDocumento()
    {
        ApresentacaoDeDocumento documento = ApresentacaoDeDocumento.Criar(Guid.NewGuid(), Guid.NewGuid(), _exigencia, null, null).Value!;

        documento.TipoDocumentoCodigo.Should().Be(_exigencia.TipoDocumentoCodigo);
    }

    [Fact]
    public void PassarAoPreenchimento_OutroPreenchimento_MudaSoOPreenchimento()
    {
        ApresentacaoDeDocumento documento = ApresentacaoDeDocumento.Criar(Guid.NewGuid(), Guid.NewGuid(), _exigencia, "FAMILIA", "pessoa-1").Value!;
        var antes = new { documento.Id, documento.InscricaoId, documento.ExigenciaId, documento.GrupoCodigo, documento.MembroId };
        Guid outro = Guid.NewGuid();

        documento.PassarAoPreenchimento(outro);

        documento.PreenchimentoId.Should().Be(outro);
        new { documento.Id, documento.InscricaoId, documento.ExigenciaId, documento.GrupoCodigo, documento.MembroId }.Should().Be(antes);
    }

    [Theory]
    [InlineData("FAMILIA", null)]
    [InlineData(null, "pessoa-1")]
    public void Criar_ApenasGrupoOuPessoa_Recusa(string? grupo, string? membro) =>
        ApresentacaoDeDocumento.Criar(Guid.NewGuid(), Guid.NewGuid(), _exigencia, grupo, membro).IsFailure.Should().BeTrue();
}
