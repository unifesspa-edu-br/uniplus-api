namespace Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;

using System.Text.Json;

using Domain.Entities;
using Domain.Errors;
using Domain.Services;
using Domain.ValueObjects;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>Compõe as recusas independentes do envio sobre o preenchimento final, antes de qualquer gravação.</summary>
public sealed class ConferenciaDoEnvioDaInscricao(
    ConferenciaDasRespostasDoEnvio conferencia,
    DocumentosEnviadosDaInscricao documentos,
    IResolvedorFusoInstitucional fuso,
    IUserContext usuario)
{
    public async Task<Result<EnvioConferido>> ConferirAsync(EnvioPreparado pedido, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        RespostasDoEnvio respostas = ConferenciaDasRespostasDoEnvio.Receber(pedido.Inscricao.Formulario.Preenchimento, pedido.Recebido, pedido.Contexto.Admitidas);
        return respostas.Recusas.Any(static r => r.Error.Code == InscricaoErrorCodes.GrupoIdDuplicado)
            ? Result<EnvioConferido>.ValidationFailure(respostas.Recusas)
            : await ConferirAvaliacaoAsync(pedido, respostas, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<EnvioConferido>> ConferirAvaliacaoAsync(
        EnvioPreparado pedido, RespostasDoEnvio respostas, CancellationToken cancellationToken)
    {
        ConferenciaDosEnderecos endereco = await conferencia.ConferirEnderecosAsync(respostas, pedido.Contexto.Admitidas, cancellationToken).ConfigureAwait(false);
        Result<TimeZoneInfo> resolvido = fuso.Resolver();
        return resolvido.IsFailure
            ? Result<EnvioConferido>.Failure(resolvido.Error!)
            : await AvaliarAsync(PrepararAvaliacao(pedido, respostas.Mesclado, endereco, resolvido.Value!), respostas, cancellationToken).ConfigureAwait(false);
    }

    private static AvaliacaoDoEnvio PrepararAvaliacao(EnvioPreparado pedido, CorpoDoRascunho mesclado, ConferenciaDosEnderecos endereco, TimeZoneInfo fuso)
    {
        EnvioDasRespostas envio = new(pedido.Instante, fuso);
        DateOnly? dia = DerivadosDoSistemaInscricao.IdadeCitada(pedido.Contexto.Configuracao)
            && pedido.Contexto.Admitidas.Formularios.FormularioDoDado(DerivadosDoSistemaInscricao.IdadeNaDataDoEnvio) is not null
                ? DerivadosDoSistemaInscricao.DiaDaIdade(pedido.Inscricao, envio.Dia) : null;
        DerivadosCalculados derivados = DerivadosDoSistemaInscricao.Calcular(mesclado.Respostas, pedido.Contexto.DatasDeReferenciaDosDados, endereco, dia, pedido.Inscricao.Formulario);
        return new AvaliacaoDoEnvio(pedido, mesclado, endereco, derivados, envio);
    }

    private async Task<Result<EnvioConferido>> AvaliarAsync(
        AvaliacaoDoEnvio entrada, RespostasDoEnvio respostas, CancellationToken cancellationToken)
    {
        ArquivosDaInscricao arquivos = await documentos.CarregarAsync(entrada.Pedido.Inscricao.Id, entrada.Pedido.Correcoes, cancellationToken).ConfigureAwait(false);
        Result<ResultadoDaAvaliacaoDaInscricao> avaliacao = AvaliacaoDaInscricaoPorOpcao.Avaliar(entrada.Pedido.Contexto, EntradaDaAvaliacaoDaInscricao.Montar(
            DerivadosDoSistemaInscricao.ComOsDerivados(entrada.Pedido.Contexto.Admitidas.Definicoes), new EntradaDaAvaliacaoDaInscricao(entrada.Mesclado.Respostas,
            CalculosGravadosDaFamilia.Incorporar(InscricaoRequestMapper.ParaAvaliacao(entrada.Mesclado.Grupos), entrada.Pedido.Inscricao.Formulario.Preenchimento), DadosConhecidos(entrada.Derivados),
            AvaliacaoDaInscricao.CodigosDasPaginasAvaliadas(entrada.Pedido.Contexto.Configuracao),
            entrada.Envio, arquivos.ApresentacoesVerificadas(), NaFaseDaInscricao: true)));
        return avaliacao.IsFailure
            ? Result<EnvioConferido>.Failure(avaliacao.Error!)
            : await ConferirMunicipiosAsync(entrada, arquivos.ParaOEnvio(avaliacao.Value!.Documentos, entrada.Mesclado.Grupos), avaliacao.Value!, respostas, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<EnvioConferido>> ConferirMunicipiosAsync(
        AvaliacaoDoEnvio entrada, ArquivosDaInscricao arquivos, ResultadoDaAvaliacaoDaInscricao avaliacao,
        RespostasDoEnvio respostas, CancellationToken cancellationToken)
    {
        ResultadoDaConferenciaDosMunicipios conferidos = await conferencia.ConferirValoresEMunicipiosAsync(
            respostas, entrada.Pedido.Contexto, avaliacao.Formulario, cancellationToken).ConfigureAwait(false);
        RespostasAdmitidas admitidas = entrada.Pedido.Contexto.Admitidas with { NomeCivilDoLogin = usuario.NomeCompleto, NomeSocialDoLogin = usuario.NomeSocial };
        EnvioConferido envio = new(entrada, arquivos, avaliacao, conferidos, admitidas);
        Concluir(envio, respostas);
        return ResultadoDaConferencia(envio, respostas.Recusas);
    }

    private static void Concluir(EnvioConferido envio, RespostasDoEnvio respostas)
    {
        ContextoDaVersaoFixada contexto = envio.Entrada.Pedido.Contexto;
        DependenciaDoGeo? dependencia = ConferenciaDasRespostasDoEnvio.DependenciaDoGeoForaDoAr(respostas, contexto, envio.Entrada.Derivados, envio.Entrada.Endereco);
        ConferenciaDasRespostasDoEnvio.Concluir(respostas, RecusasDaInscricao(envio, dependencia), contexto with { Admitidas = envio.Admitidas },
            envio.Avaliacao.Formulario, envio.Municipios, dependencia, envio.Entrada.Envio.Dia);
    }

    private static Result<EnvioConferido> ResultadoDaConferencia(EnvioConferido envio, List<FieldError> recusas)
    {
        if (recusas.Count > 0) return Result<EnvioConferido>.ValidationFailure([.. recusas]);
        return (envio.Entrada.Endereco.GeoIndisponivel ?? envio.Municipios.GeoIndisponivel) is { } indisponivel
            ? Result<EnvioConferido>.Failure(indisponivel)
            : Result<EnvioConferido>.Success(envio);
    }

    private static IEnumerable<FieldError> RecusasDaInscricao(EnvioConferido envio, DependenciaDoGeo? dependencia)
    {
        EnvioPreparado pedido = envio.Entrada.Pedido;
        OpcoesDeCursoDaInscricao opcoes = OpcoesDeCursoDaInscricao.Reidratar(pedido.Request.OfertaCursoId, pedido.Request.OfertaCursoSegundaOpcaoId, pedido.Request.OfertaCursoListaDeEsperaId);
        return pedido.Inscricao.RecusasDoEnvio(PreenchimentoDoCandidato.ParaValidacao(opcoes, pedido.Recebido.Respostas, pedido.Recebido.Grupos, pedido.Recebido.Aceites), envio.Admitidas,
                new ApuracaoDoEnvio(envio.Avaliacao, envio.Entrada.Derivados.Valores, DerivadosDoSistemaInscricao.DefinicoesDasRespostas, []), envio.Arquivos.EmVerificacao())
            .Concat(ModalidadesDoEnvio.DaAvaliacao(dependencia?.SemAsModalidadesDoGeo(envio.Avaliacao,
                pedido.Contexto.ConfiguracaoDaPrimeiraOpcao, pedido.Contexto.ConfiguracaoDaSegundaOpcao) ?? envio.Avaliacao, opcoes).Recusas(opcoes, envio.Admitidas));
    }

    private static Dictionary<string, DadoResolvido> DadosConhecidos(DerivadosCalculados derivados)
    {
        Dictionary<string, DadoResolvido> dados = derivados.Valores.ToDictionary(static d => d.Key, static d => DadoResolvido.Resolvido(d.Value), StringComparer.Ordinal);
        foreach (string indeterminado in derivados.Indeterminados)
        {
            dados[indeterminado] = DadoResolvido.Indeterminado();
        }
        return dados;
    }
}

/// <summary>O preenchimento mesclado e os dados usados para avaliar o envio, no mesmo dia institucional.</summary>
public sealed record AvaliacaoDoEnvio(
    EnvioPreparado Pedido, CorpoDoRascunho Mesclado, ConferenciaDosEnderecos Endereco, DerivadosCalculados Derivados, EnvioDasRespostas Envio);

/// <summary>O envio sem recusas, com os documentos e os municípios conferidos para registrar a evidência.</summary>
public sealed record EnvioConferido(
    AvaliacaoDoEnvio Entrada, ArquivosDaInscricao Arquivos, ResultadoDaAvaliacaoDaInscricao Avaliacao, ResultadoDaConferenciaDosMunicipios Municipios, RespostasAdmitidas Admitidas);
