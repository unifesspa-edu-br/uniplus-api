namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Convocacoes;

using System.Text;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

using DocumentoCongelado = Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao.DocumentoCongelado;

public sealed class VersoesDoProcessoLidasTests
{
    private static readonly DateTimeOffset Primeira = new(2027, 1, 10, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Retificacao = Primeira.AddDays(10);
    private static readonly DocumentoCongelado Documento =
        new(Encoding.UTF8.GetBytes("{}"), "0.0.22", "canonical-json/sha256@v1", new string('a', 64));

    [Fact(DisplayName = "No instante vale a maior vigência já iniciada e, no empate de vigência, o maior número")]
    public void VigenteEm_ProcessoRetificado_SegueAVigenciaEDepoisONumero()
    {
        VersaoConfiguracao abertura = VersaoConfiguracao.Abrir(Guid.CreateVersion7(), Documento, Guid.CreateVersion7(), "conta", Primeira);
        VersaoConfiguracao segunda = Suceder(abertura, Retificacao);
        // O relógio atrasado não põe a sucessora antes da anterior: as duas passam a vigorar no mesmo instante.
        VersaoConfiguracao terceira = Suceder(segunda, Retificacao.AddDays(-5));
        VersoesDoProcessoLidas versoes = new([abertura, segunda, terceira], Substitute.For<IRegistroCodecsEnvelope>(), BancasDaUnidade.Nenhuma);

        versoes.VigenteEm(Primeira.AddTicks(-1)).Should().BeNull();
        versoes.VigenteEm(Primeira).Should().BeSameAs(abertura);
        versoes.VigenteEm(Retificacao.AddTicks(-1)).Should().BeSameAs(abertura);
        versoes.VigenteEm(Retificacao).Should().BeSameAs(terceira);
    }

    private static VersaoConfiguracao Suceder(VersaoConfiguracao anterior, DateTimeOffset instante) =>
        VersaoConfiguracao.Suceder(anterior, Documento, Guid.CreateVersion7(), "conta", instante);
}
