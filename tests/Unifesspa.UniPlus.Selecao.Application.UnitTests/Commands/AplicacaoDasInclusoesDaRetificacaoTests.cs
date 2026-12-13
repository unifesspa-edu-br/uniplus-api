namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;
using AwesomeAssertions;
using NSubstitute;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;
using Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class AplicacaoDasInclusoesDaRetificacaoTests
{
    [Fact]
    public async Task AplicarAsync_InclusaoEExigenciaRecusadas_ConsultaUmaVezEReuneAsCausas()
    {
        CenarioDoRascunho cadastros = new();
        ProcessoSeletivo processo = PublicacaoDeTeste.NovoProcessoConforme();
        VersaoConfiguracao versaoBase = PublicacaoDeTeste.Publicar(processo);
        DocumentoDaRetificacao documento = Documento();
        Result<DocumentoAplicado> resultado = await Servico(cadastros).AplicarAsync(documento, versaoBase, processo,
            new InstanteDoComando(DateTimeOffset.UtcNow, DateOnly.FromDateTime(DateTime.UtcNow)), CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Origem.PartesRecusadas.Select(p => p.Causa.Field).Should().Contain("/cronograma/fases/3/tipoFaseCodigo");
        resultado.Value.Origem.PartesRecusadas.Select(p => p.Causa.Field).Should().Contain("/documentosExigidos/exigencias/2/tipoDocumentoCodigo");
        await cadastros.TiposFase.Received(1).ListarVivasPorCodigosAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>());
        await cadastros.TiposDeDocumento.Received(1).ListarVivosPorCodigosAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>());
    }

    private static DocumentoDaRetificacao Documento()
    {
        DeclaracoesDoDocumento declaracoes = new(new(null, null, null, null, null, null, null),
            [new(3, "nova_fase", new("AUSENTE", null), new(null, null), new([], null, null), [], null)])
        { Exigencias = new([new(2, "nova_exigencia", "AUSENTE", null, null, null)], []) };
        AlteracoesDoDocumento alteracoes = new([new("/cronograma/fases", "nova_fase", null, "/cronograma/fases/3", TipoDaAlteracao.ParteIncluida), new("/documentosExigidos", null, "campo", "/documentosExigidos", TipoDaAlteracao.CampoAlterado)]);
        return new(alteracoes, new([], []), declaracoes, new JsonObject());
    }

    private static AplicacaoDoDocumentoDaRetificacao Servico(CenarioDoRascunho cadastros)
    {
        IProcessoSeletivoRepository repositorio = Substitute.For<IProcessoSeletivoRepository>();
        repositorio.ObterVersoesAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns([]);
        LeituraDasExigenciasDaRetificacao exigencias = new(cadastros.CadastrosCitados,
            new ExigenciasJaPublicadas(repositorio, Substitute.For<IRegistroCodecsEnvelope>()),
            new ComparacaoComAVersaoBase(Substitute.For<IProjecaoDaVersaoPublicada>(), ServicosDoCongelamentoDeTeste.EsquemaVazio()));
        return new(exigencias, new LeituraDasInclusoesDaRetificacao(cadastros.CadastrosCitados));
    }
}
