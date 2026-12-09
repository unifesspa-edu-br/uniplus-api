namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class NomesDosCertamesPersistenciaTests(InscricaoDbFixture fixture)
{
    [Fact]
    public async Task ObterNomes_ComCertameExistenteEDesconhecido_RetornaSomenteDivulgado()
    {
        ProcessoSeletivo processo = ProcessosDeInscricaoDeTeste.NovoProcessoDeInscricao(nameof(ObterNomes_ComCertameExistenteEDesconhecido_RetornaSomenteDivulgado));
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        await PublicacaoDoProcessoDeTeste.PublicarEDivulgarAsync(contexto, processo);
        CertameDivulgadoRepository repositorio = new(contexto);
        CertameDivulgado divulgado = (await repositorio.ObterParaLeituraAsync(processo.Id))!;
        Dictionary<Guid, string> nomes = await repositorio.ObterNomesAsync([processo.Id, Guid.NewGuid()]);
        nomes.Should().ContainSingle().Which.Should().Be(new KeyValuePair<Guid, string>(processo.Id, divulgado.Nome));
    }
}
