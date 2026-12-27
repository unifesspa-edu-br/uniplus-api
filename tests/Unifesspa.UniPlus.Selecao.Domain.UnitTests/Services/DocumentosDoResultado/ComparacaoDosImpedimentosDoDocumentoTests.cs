namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services.DocumentosDoResultado;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

public sealed class ComparacaoDosImpedimentosDoDocumentoTests
{
    [Theory(DisplayName = "A consulta informa a falta de assinatura em cada parte do documento")]
    [InlineData(1, PublicacaoDoResultadoErrorCodes.SemArquivoAssinado)]
    [InlineData(2, null)]
    public async Task Consultar_PartesAssinadas_InformaSomenteARecusaPorFalta(int quantidade, string? esperado)
    {
        CenarioDosImpedimentosDaPublicacao cenario = new();
        DocumentoDoResultado documento = await cenario.ComDocumentoAsync(SituacaoDoDocumentoDoResultado.Pronto);
        cenario.Assinar(documento, quantidade);

        string? codigo = await cenario.CodigoDaConsultaAsync();

        codigo.Should().Be(esperado);
    }

    public enum Estado { SemDocumento, EmGeracao, Substituido, DadosMudaram, SemAssinado, TodosAssinados }

    [Theory(DisplayName = "A consulta e a conferência da lista informam a mesma causa do documento")]
    [InlineData(Estado.SemDocumento, PublicacaoDoResultadoErrorCodes.DocumentoNaoGerado)]
    [InlineData(Estado.EmGeracao, PublicacaoDoResultadoErrorCodes.DocumentoNaoGerado)]
    [InlineData(Estado.Substituido, PublicacaoDoResultadoErrorCodes.DocumentoDesatualizado)]
    [InlineData(Estado.DadosMudaram, PublicacaoDoResultadoErrorCodes.DocumentoDesatualizado)]
    [InlineData(Estado.SemAssinado, PublicacaoDoResultadoErrorCodes.SemArquivoAssinado)]
    [InlineData(Estado.TodosAssinados, null)]
    public async Task Conferir_EstadosDoDocumento_InformaAMesmaCausa(Estado estado, string? esperado)
    {
        CenarioDosImpedimentosDaPublicacao cenario = new();
        DocumentoDoResultado? documento = await PrepararAsync(cenario, estado);
        (Guid ArquivoId, Guid AssinadoId)[] pares = estado == Estado.TodosAssinados ? cenario.Assinar(documento!, 2) : [];

        string? consulta = await cenario.CodigoDaConsultaAsync();
        string? lista = await cenario.CodigoDaListaAsync(documento, pares);

        consulta.Should().Be(esperado);
        lista.Should().Be(consulta);
    }

    private static async Task<DocumentoDoResultado?> PrepararAsync(CenarioDosImpedimentosDaPublicacao cenario, Estado estado)
    {
        if (estado == Estado.SemDocumento) return null;
        SituacaoDoDocumentoDoResultado situacao = estado switch
        {
            Estado.EmGeracao => SituacaoDoDocumentoDoResultado.EmGeracao,
            Estado.Substituido => SituacaoDoDocumentoDoResultado.Substituido,
            _ => SituacaoDoDocumentoDoResultado.Pronto,
        };
        DocumentoDoResultado documento = await cenario.ComDocumentoAsync(situacao);
        if (estado == Estado.DadosMudaram)
            cenario.Classificacao.Nomes.LerGravadosAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
                .Returns(chamada => chamada.ArgAt<IReadOnlyCollection<Guid>>(0).Select(static id => new NomeGravado(id, "NOME", "\"Nome fictício alterado\"", false)).ToArray());
        return documento;
    }
}
