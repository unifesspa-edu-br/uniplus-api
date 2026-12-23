namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Um cadastro cujos documentos se leem.</summary>
/// <param name="AvaliacaoId">Identifica o cadastro no resultado.</param>
/// <param name="Cadastro">O cadastro, com a banca na versão da configuração que a chamada segue.</param>
/// <param name="Exigencias">As exigências cujos documentos a banca abre, para decidir ou só para conferir.</param>
internal sealed record CadastroALer(Guid AvaliacaoId, CadastroNaVersao Cadastro, ExigenciasDaBanca Exigencias);

/// <summary>O que a banca analisa num cadastro.</summary>
/// <param name="Documentos">
/// Os documentos exigidos da pessoa candidata e dos membros, na ordem do edital, com os que ainda não se sabe se são exigidos.
/// </param>
/// <param name="Dados">Os dados que a etapa analisa, pelo código.</param>
/// <param name="EnviadoEm">O envio mais recente de um formulário desta convocação; nulo quando nenhum foi enviado.</param>
/// <param name="ComprovantesVigentes">
/// O comprovante de cada envio que trouxe um dos documentos e o mais recente de cada formulário enviado nesta convocação, sem repetição.
/// </param>
internal sealed record DocumentosEDadosDoCadastro(
    IReadOnlyList<DocumentoDoCadastro> Documentos, DadosAnalisados Dados, DateTimeOffset? EnviadoEm, IReadOnlyList<Guid> ComprovantesVigentes)
{
    /// <summary>O valor desses dados: o que a pessoa candidata declarou e os dados calculados.</summary>
    internal required DadosAnalisadosLidos DadosLidos { get; init; }

    /// <summary>Os documentos que uma resposta dispensou; nulo para quem não os recebe.</summary>
    internal IReadOnlyList<DispensaLida>? Dispensas { get; init; }

    /// <summary>Os nomes da pessoa candidata e, para a banca que os vê, o CPF dela e as pessoas da família.</summary>
    internal required IdentificacaoNoCadastro Identificacao { get; init; }

    /// <summary>O comprovante mais recente de cada envio cujas respostas a leitura usa, mesmo sem documento.</summary>
    internal IReadOnlyList<Guid> ComprovantesDasRespostas { get; init; } = [];

    /// <summary>O último comprovante desta convocação de cada formulário que a pessoa enviou nela.</summary>
    internal IReadOnlyDictionary<string, Guid> ComprovantesDosFormularios { get; init; } =
        new Dictionary<string, Guid>(StringComparer.Ordinal);

    /// <summary>Tudo de que a leitura saiu: forma a versão do cadastro, para que uma resposta enviada de novo a mude.</summary>
    internal IReadOnlyList<Guid> ComprovantesDaRevisao => [.. ComprovantesVigentes.Union(ComprovantesDasRespostas)];

    /// <summary>As regras de comprovação da versão que a chamada segue, diante do que a pessoa enviou.</summary>
    internal required ComprovacaoDoCadastro Comprovacao { get; init; }

    /// <summary>Se ainda não se sabe se a pessoa passa pela etapa.</summary>
    internal required bool PublicoIndefinido { get; init; }

    /// <summary>
    /// Os documentos que cabe à banca decidir. Quem confere e pede reenvio não decide documento. Enquanto não se sabe se a pessoa passa
    /// pela etapa, nenhum arquivo se abre e nenhum documento se decide.
    /// </summary>
    internal ItensDaAnalise ParaAAnalise(BancaDaEtapa banca, Guid avaliacaoId) => ItensDaAnalise.DaEtapa(banca.EtapaProcessoId, avaliacaoId,
        PublicoIndefinido || banca.Tipo.Papel != PapelDaBanca.AvaliaOMerito
            ? []
            : [.. Documentos.Select(static documento => documento.ParaAAnalise())], Comprovacao);
}

/// <summary>Um documento da pessoa candidata ou de um membro, tenha sido entregue ou não.</summary>
/// <param name="Exigencia">A exigência, como está na versão que a chamada segue.</param>
/// <param name="GrupoCodigo">O grupo da pessoa a quem o documento se refere; nulo quando é a própria pessoa candidata.</param>
/// <param name="OcorrenciaId">A pessoa do grupo a quem o documento se refere.</param>
/// <param name="Dispensada">Se outro documento já cumpriu o grupo de comprovação, e este não é mais necessário.</param>
/// <param name="AcessoPermitido">Se quem consulta pode abrir os arquivos.</param>
/// <param name="Arquivos">Os arquivos verificados; vazio quando o documento não foi entregue.</param>
/// <param name="Comprovante">
/// O comprovante do último envio do formulário que trouxe o documento, que pode ser anterior a esta convocação; nulo quando ele não foi entregue.
/// </param>
internal sealed record DocumentoDoCadastro(DocumentoExigido Exigencia, string? GrupoCodigo, string? OcorrenciaId, bool Dispensada,
    bool AcessoPermitido, IReadOnlyList<ArquivoDoCadastro> Arquivos, ComprovanteDoEnvio? Comprovante)
{
    /// <summary>
    /// Se ainda não se sabe se a exigência se aplica, por faltar resposta ou por depender de fase posterior, ou se a pessoa passa pela etapa.
    /// A condição dela não abre nenhum dado.
    /// </summary>
    internal bool Indefinida { get; init; }

    /// <summary>Se a exigência não se decide porque o vínculo ativo de graduação da pessoa não foi verificado até o envio.</summary>
    internal bool VinculoNaoVerificado { get; init; }

    /// <summary>A pessoa do grupo, como a banca a identifica; nula quando o documento é de exigência que não se repete por pessoa.</summary>
    internal PessoaDoItemDto? Pessoa { get; init; }

    /// <summary>Os dados que o documento comprova; nulo quando a exigência não declara nenhum ou não se sabe se a pessoa passa pela etapa.</summary>
    internal DadosComprovadosPeloDocumento? Comprovados { get; init; }

    internal bool ConteudoPrecisaSerJulgado => Arquivos.Count > 0;

    /// <summary>Se o documento foi entregue e quem consulta não pode abri-lo.</summary>
    internal bool SemAcesso => ConteudoPrecisaSerJulgado && !AcessoPermitido;

    /// <summary>
    /// O que este documento pede à banca. A exigência que ainda não se sabe se vale conta como as outras (UNI-REQ-0070): a que falta e a
    /// que foi entregue precisam de decisão.
    /// </summary>
    internal ExigenciaDoCadastro ParaAAnalise() => new(Exigencia.Id, OcorrenciaId, Exigencia.ExigidoNaEtapaId,
        Exigencia.Obrigatorio, Dispensada, TemArquivo: ConteudoPrecisaSerJulgado);
}

/// <summary>Um arquivo verificado de um documento.</summary>
/// <param name="Id">A identificação do arquivo.</param>
/// <param name="Rotulo">O nome com que a pessoa candidata também o vê, como «Arquivo 1».</param>
/// <param name="Formato">O formato que a verificação encontrou.</param>
/// <param name="TamanhoBytes">O tamanho verificado.</param>
/// <param name="HashSha256">O resumo do conteúdo, para a decisão registrar o que foi analisado; não vai a nenhuma resposta da API.</param>
internal sealed record ArquivoDoCadastro(Guid Id, string Rotulo, FormatoPermitido Formato, long TamanhoBytes, string HashSha256);
