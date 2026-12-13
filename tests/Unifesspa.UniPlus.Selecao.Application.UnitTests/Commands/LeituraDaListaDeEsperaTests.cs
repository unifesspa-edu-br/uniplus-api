namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class LeituraDaListaDeEsperaTests
{
    [Fact]
    public void De_IndicacaoNaInscricao_RetornaIndicacaoEDeclaracao()
    {
        Guid oferta = Guid.CreateVersion7();
        Inscricao inscricao = SalvarDeTeste.NovaInscricao(PersonasDeTeste.FernandaDrumond, "conta-1", Guid.CreateVersion7());
        RespostasAdmitidas admitidas = RespostasAdmitidasDeTeste.ComFormularioDoCpf() with { OfertasDeCurso = new HashSet<Guid> { oferta }, OpcoesDeCurso = new(1, true) };
        PreenchimentoDoCandidato corpo = PreenchimentoDoCandidato.ParaValidacao(OpcoesDeCursoDaInscricao.Reidratar(oferta, null, oferta),
            new Dictionary<string, JsonElement>(), new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), []);
        inscricao.Salvar(corpo, admitidas, PrecondicaoIfMatch.DeTags([inscricao.ETag])).IsSuccess.Should().BeTrue();

        InscricaoDto dto = InscricaoDto.De(inscricao, ExemplosDoContratoDeInscricao.Inscricao.Avaliacao, InscricaoDto.EscolhasDe(inscricao, admitidas.OpcoesDeCurso, []), []);

        dto.EscolhasDeCurso.IndicaCursoDaListaDeEspera.Should().BeTrue();
        dto.EscolhasDeCurso.OfertaCursoListaDeEsperaId.Should().Be(oferta);
    }
}
