namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static InscricaoDeTeste;

public sealed class RetificacaoDaListaDeEsperaTests
{
    private static readonly Guid Segunda = Guid.CreateVersion7();
    private static RespostasAdmitidas ComPergunta => Admitidas with
    {
        OfertasDeCurso = new HashSet<Guid> { OfertaDoProcesso, Segunda },
        OpcoesDeCurso = new(2, true),
    };

    [Fact]
    public void Salvar_SemIndicacao_SubstituiEscolhaAnterior()
    {
        Inscricao inscricao = NovaInscricao();
        OpcoesDeCursoDaInscricao anterior = OpcoesDeCursoDaInscricao.Reidratar(OfertaDoProcesso, Segunda, Segunda);
        PreenchimentoDoCandidato primeiro = PreenchimentoDoCandidato.ParaValidacao(anterior, Respostas(), SemGrupos(), SemAceites());
        inscricao.Salvar(primeiro, ComPergunta, PrecondicaoIfMatch.DeTags([inscricao.ETag])).IsSuccess.Should().BeTrue();
        PreenchimentoDoCandidato semIndicacao = primeiro.ComOpcoes(OpcoesDeCursoDaInscricao.Reidratar(OfertaDoProcesso, Segunda));

        inscricao.Salvar(semIndicacao, ComPergunta, PrecondicaoIfMatch.DeTags([inscricao.ETag])).IsSuccess.Should().BeTrue();

        inscricao.Formulario.Preenchimento.Opcoes.ListaDeEspera.Should().BeNull();
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void AdotarVersao_DesligaPerguntaOuRetiraCurso_LimpaIndicacao(bool pergunta, bool mantemSegunda)
    {
        Inscricao inscricao = NovaInscricao();
        OpcoesDeCursoDaInscricao opcoes = OpcoesDeCursoDaInscricao.Reidratar(OfertaDoProcesso, Segunda, Segunda);
        PreenchimentoDoCandidato preenchimento = PreenchimentoDoCandidato.ParaValidacao(opcoes, Respostas(), SemGrupos(), SemAceites());
        inscricao.Salvar(preenchimento, ComPergunta, PrecondicaoIfMatch.DeTags([inscricao.ETag])).IsSuccess.Should().BeTrue();
        RespostasAdmitidas nova = ComPergunta with { OpcoesDeCurso = new(2, pergunta), OfertasDeCurso = mantemSegunda ? ComPergunta.OfertasDeCurso : new HashSet<Guid> { OfertaDoProcesso } };

        inscricao.AdotarVersao(Guid.CreateVersion7(), nova).IsSuccess.Should().BeTrue();

        inscricao.Formulario.Preenchimento.Opcoes.ListaDeEspera.Should().BeNull();
    }
}
