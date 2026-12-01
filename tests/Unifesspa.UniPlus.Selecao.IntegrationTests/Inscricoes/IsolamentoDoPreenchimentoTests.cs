namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDaInscricaoGravada;

[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class IsolamentoDoPreenchimentoTests(InscricaoDbFixture fixture)
{
    [Fact(DisplayName = "Regravar a inscrição conserva todas as linhas do outro preenchimento da mesma fase")]
    public async Task Atualizar_InscricaoComOutroPreenchimentoDaMesmaFase_ConservaTodasAsLinhas()
    {
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.FernandaDrumond, Guid.CreateVersion7());
        PreenchimentoDoCandidato preenchimento = PreenchimentoDoCandidato.ParaValidacao(OpcoesDeCursoDaInscricao.Reidratar(null, null), Respostas(("NOME_SOCIAL", "Ariel")), SemGrupos(), []);
        inscricao.Salvar(preenchimento, Admitidas, PrecondicaoDe(inscricao)).IsSuccess.Should().BeTrue();
        await new CenarioDaInscricaoGravada(fixture).GravarAsync(inscricao);
        (List<string> antes, List<string> depois) = await new CenarioDoIsolamentoDoPreenchimento(fixture).AlterarInscricaoAsync(inscricao.Id);
        antes.Should().HaveCount(6);
        depois.Should().BeEquivalentTo(antes);
    }
}
