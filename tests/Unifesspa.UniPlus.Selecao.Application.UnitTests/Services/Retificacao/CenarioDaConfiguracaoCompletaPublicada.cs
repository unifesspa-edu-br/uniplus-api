namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Retificacao;

using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Retificacao.PublicacaoDoDocumentoDeTeste;

/// <summary>
/// A configuração completa publicada, com a versão gravada pelo escritor real e lida de volta pelo leitor real: a análise e o envio
/// da retificação comparam o arquivo com o que o registro guarda, e não com os objetos do processo que a aplicação altera.
/// </summary>
internal sealed class CenarioDaConfiguracaoCompletaPublicada
{
    private static readonly EsquemaDoDocumentoDaConfiguracao Esquema = new();
    private readonly ProcessoSeletivo _processo;
    private readonly ServicosDoCongelamentoDeTeste _servicos;

    private CenarioDaConfiguracaoCompletaPublicada(ProcessoSeletivo processo, ServicosDoCongelamentoDeTeste servicos)
    {
        _processo = processo;
        _servicos = servicos;
    }

    internal static async Task<IReadOnlyList<FieldError>> EnviarAsync(JsonObject enviado) => await Criar().RetificarAsync(enviado);

    internal static async Task<AnaliseDaRetificacaoDto> AnalisarAsync(JsonObject enviado) => await Criar().ConsultarAsync(enviado);

    private static CenarioDaConfiguracaoCompletaPublicada Criar()
    {
        (ProcessoSeletivo processo, VersaoConfiguracao versao) = PublicarComOProcesso(Completo());
        MarcarComoPublicado(processo, versao);
        ServicosDoCongelamentoDeTeste servicos = CenarioDeRetificacaoPublicada.DaVersaoPublicada(processo, versao).Servicos;
        servicos.ComCodecs(new EnvelopeCodec());
        Result<EnvelopeReidratado> lida = servicos.Codecs.Reidratar(versao);
        lida.IsSuccess.Should().BeTrue(lida.Error?.Message);
        servicos.Comparacao = Comparacao;
        servicos.Repositorio.ObterComConfiguracaoAsync(processo.Id, Arg.Any<CancellationToken>()).Returns(processo);
        servicos.Geo.ConferirMunicipioAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(Result<string>.Success(NomeDoMunicipio));
        return new(processo, servicos);
    }

    private async Task<IReadOnlyList<FieldError>> RetificarAsync(JsonObject enviado)
    {
        (Result<string> resposta, _) = await RetificarProcessoSeletivoCommandHandler.Handle(Comando(enviado),
            new(_servicos.Repositorio, _servicos.Congelamento(), _servicos.LeituraDaBase(), _servicos.LeituraDoPedido(Esquema), Comparacao,
                Substitute.For<IComposicaoDaBancaRepository>()), CancellationToken.None);
        return resposta.Errors;
    }

    private async Task<AnaliseDaRetificacaoDto> ConsultarAsync(JsonObject enviado)
    {
        IVerificadorDeAcesso acesso = Substitute.For<IVerificadorDeAcesso>();
        acesso.ExigirAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.Permitido);
        ConferenciaDaAnaliseDaRetificacao conferencia = new(
            Comparacao, _servicos.LeituraDoInstante(), _servicos.AtoEDocumento(), _servicos.Repositorio, _servicos.Aplicacao(), _servicos.Conferencia(), _servicos.AssinantesDasFasesNaAnalise());
        AnaliseDaRetificacao servico = new(
            _servicos.Repositorio, acesso, _servicos.UnitOfWork, _servicos.LeituraDoPedido(Esquema), _servicos.LeituraDaBase(), conferencia);
        Result<AnaliseDaRetificacaoDto> analise = await servico.AnalisarAsync(Consulta(Comando(enviado)), CancellationToken.None);
        analise.IsSuccess.Should().BeTrue(string.Join('\n', analise.Errors.Select(static erro => $"{erro.Field}: {erro.Error.Message}")));
        return analise.Value!;
    }

    private RetificarProcessoSeletivoCommand Comando(JsonObject enviado) => new(_processo.Id, PrecondicaoIfMatch.Curinga, enviado.ToJsonString(), "Correção",
        new EditalDeclarado("001/2026-R1", null, null, Guid.CreateVersion7(), null), PublicacaoDeTeste.NovoAto());

    private static AnalisarRetificacaoQuery Consulta(RetificarProcessoSeletivoCommand comando) =>
        new(comando.ProcessoSeletivoId, comando.Precondicao, JsonSerializer.Deserialize<JsonElement>(comando.Configuracao!),
            comando.CiclosNovos, comando.Edital.PeriodoInscricaoInicio, comando.Edital.PeriodoInscricaoFim, comando.Ato!.TipoAtoCodigo);
}
