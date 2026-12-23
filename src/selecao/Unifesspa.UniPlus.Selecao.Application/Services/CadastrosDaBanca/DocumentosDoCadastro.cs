namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Os documentos e os dados que a banca analisa em cada cadastro. O documento é o vigente da inscrição, ainda que tenha vindo dela ou de
/// convocação anterior (ADR-0187, UNI-REQ-0665). O acesso é decidido pelas classes que a configuração declara e registrado antes de
/// qualquer leitura.
/// </summary>
public sealed class DocumentosDoCadastro(AcessoAoConteudoDoCadastro acesso, LeituraDosCadastros leitura, ApuracaoDosCadastros apuracao)
{
    internal const int CadastrosPorConsulta = 100;

    /// <summary>Quem chama já conferiu que a pessoa pode abrir cada cadastro.</summary>
    /// <returns>Cada cadastro pela avaliação dele, ou a falha da apuração, que vale para todos: a lista incompleta pareceria completa.</returns>
    internal async Task<Result<IReadOnlyDictionary<Guid, DocumentosEDadosDoCadastro>>> ObterAsync(
        IReadOnlyCollection<CadastroALer> cadastros, DecisaoPermitida decisao, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(cadastros.Count, CadastrosPorConsulta, nameof(cadastros));
        DaMesmaVersao[] grupos = [.. cadastros.GroupBy(ChaveDaVersao).Select(DaMesmaVersao.De)];
        IPermissoesDaProjecao permissoes = await acesso.DecidirAsync(decisao, [.. cadastros.Select(static pedido => pedido.Cadastro.Encaminhamento.InscricaoId)],
            grupos.SelectMany(static grupo => grupo.Classes()), cancellationToken).ConfigureAwait(false);
        Dictionary<Guid, DocumentosEDadosDoCadastro> obtidos = [];
        foreach (DaMesmaVersao grupo in grupos)
        {
            IReadOnlyList<CadastroLido> lidos = await leitura.LerAsync(grupo.Cadastros, cancellationToken).ConfigureAwait(false);
            Result<IReadOnlyDictionary<Guid, DocumentosApurados>> apurados = await apuracao
                .ApurarAsync(grupo.Versao, grupo.Regra, lidos, cancellationToken).ConfigureAwait(false);
            if (apurados.IsFailure) return Result<IReadOnlyDictionary<Guid, DocumentosEDadosDoCadastro>>.Failure(apurados.Error!);
            foreach (CadastroLido lido in lidos) obtidos[lido.Pedido.AvaliacaoId] = Montar(lido, apurados.Value![lido.Pedido.AvaliacaoId], permissoes);
        }
        return Result<IReadOnlyDictionary<Guid, DocumentosEDadosDoCadastro>>.Success(obtidos);
    }

    private static (Guid, Guid, string, string, bool) ChaveDaVersao(CadastroALer pedido) => (pedido.Cadastro.Versao.VersaoConfiguracaoId,
        pedido.Cadastro.Banca.EtapaProcessoId, Juntas(pedido.Exigencias.DaEtapa), Juntas(pedido.Exigencias.SoParaConferir), pedido.Exigencias.MostraCpfEFamilia);

    private static string Juntas(IReadOnlySet<Guid> exigencias) => string.Join('|', exigencias.Order());

    private static DocumentosEDadosDoCadastro Montar(CadastroLido lido, DocumentosApurados apurado, IPermissoesDaProjecao permissoes)
    {
        DocumentoDoCadastro[] documentos = [.. apurado.Etapa.Documentos.Select(avaliado => Montar(lido, apurado, avaliado, permissoes))];
        return new(documentos, apurado.Etapa.Dados, lido.Envios.EnviadoEm, [.. documentos.Select(static documento => documento.Comprovante?.Id).OfType<Guid>()
            .Concat(lido.Envios.ComprovantesDaConvocacao.Select(static comprovante => comprovante.Id)).Distinct()])
        {
            Comprovacao = apurado.Etapa.Comprovacao,
            PublicoIndefinido = apurado.Etapa.PublicoIndefinido,
            ComprovantesDasRespostas = [.. lido.Envios.ComprovantesDasRespostas.Select(static comprovante => comprovante.Id)],
            Identificacao = apurado.Identificacao,
            Dispensas = apurado.Dispensas,
            DadosLidos = new(apurado.Respostas, apurado.Calculados, apurado.Rotulos, permissoes),
            ComprovantesDosFormularios = lido.Envios.ComprovantesDaConvocacao.ToDictionary(
                static comprovante => comprovante.FormularioCodigo!, static comprovante => comprovante.Id, StringComparer.Ordinal),
        };
    }

    // Sem saber se a pessoa passa pela etapa, não há por que abrir o arquivo dela.
    private static DocumentoDoCadastro Montar(
        CadastroLido lido, DocumentosApurados apurado, DocumentoAvaliado avaliado, IPermissoesDaProjecao permissoes)
    {
        (IReadOnlyList<ArquivoDoCadastro> arquivos, Guid? preenchimentoId) = lido.Arquivos.Do(avaliado);
        return new(avaliado.Documento, avaliado.GrupoCodigo, avaliado.OcorrenciaId, avaliado.DispensadoPeloGrupo,
            !apurado.Etapa.PublicoIndefinido && AcessoAoConteudoDoCadastro.PermiteOArquivo(permissoes, avaliado.Documento), arquivos,
            preenchimentoId is { } envio ? lido.Envios.ComprovanteDe(envio) : null)
        {
            Indefinida = apurado.Etapa.Indefinida(avaliado),
            VinculoNaoVerificado = lido.Envios.VinculoDe(avaliado.Documento.FormularioCodigo.Valor) is null && !DocumentosDaEtapa.SeAplica(avaliado) && ExigenciasDoVinculoAtivo.Cita(avaliado.Documento),
            Pessoa = apurado.PessoaDe(avaliado),
            Comprovados = apurado.Comprovados.GetValueOrDefault((avaliado.Documento.Id, avaliado.OcorrenciaId)),
        };
    }

    /// <summary>Os cadastros da mesma versão da configuração, etapa e exigências, com o que se analisa neles.</summary>
    private sealed record DaMesmaVersao(ConfiguracaoVigente Versao, DadosQueAEtapaAnalisa Regra, CadastroALer[] Cadastros)
    {
        internal static DaMesmaVersao De(IEnumerable<CadastroALer> cadastros)
        {
            CadastroALer[] todos = [.. cadastros];
            (ConfiguracaoVigente versao, BancaDaEtapa banca, _) = todos[0].Cadastro;
            EtapaProcesso etapa = versao.Configuracao.Avaliacao.Etapas.Single(etapa => etapa.Id == banca.EtapaProcessoId);
            return new(versao, RegraDosDadosDaEtapa.Da(versao, etapa, todos[0].Exigencias), todos);
        }

        internal IEnumerable<(NaturezaDoItem, ClassificacaoDeProtecao)> Classes() =>
            [.. Regra.ClassesDosDocumentos().Select(static classe => (NaturezaDoItem.Arquivo, classe)),
                .. Regra.ClassesDosDados().Select(static classe => (NaturezaDoItem.Dado, classe))];
    }
}
